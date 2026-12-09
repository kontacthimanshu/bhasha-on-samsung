using System.Globalization;
using System.Text;
using System.Text.Json;
using AirLearning.Capture.Contracts;
using AirLearning.Companion.Capture;
using AirLearning.Core.Coordinates;
using AirLearning.Core.Primitives;
using AirLearning.Vision.Contracts;
using AirLearning.Vision.Inference;
using AirLearning.Vision.Onnx;
using AirLearning.Vision.Pen;
using AirLearning.Vision.Pipeline;
using AirLearning.Vision.Tracking;
using AirLearning.Writing.StateMachine;

// DEV-ONLY fixture recorder (T103). It records TRAJECTORIES ONLY, never images, using the
// companion's own tracking pipeline (UVC camera → ONNX hand tracker → pinch pen → air-writing
// state machine). Every file is labelled source=recorded and carries the consent reference.
//
// Usage:
//   AirLearning.FixtureRecorder --consent CONSENT-2027-004 --writer w07 --handedness right
//       --script Latn --labels latn.A,latn.B,number:15 [--repeat 3] [--camera 0] [--models DIR] [--out DIR]

string? consent = null, writer = null, handedness = "right", script = "Latn", models = null, outDir = null;
var labels = new List<string>();
var repeat = 1;
var camera = 0;
for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--consent": consent = args[++i]; break;
        case "--writer": writer = args[++i]; break;
        case "--handedness": handedness = args[++i]; break;
        case "--script": script = args[++i]; break;
        case "--labels": labels.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
        case "--repeat": repeat = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--camera": camera = int.Parse(args[++i], CultureInfo.InvariantCulture); break;
        case "--models": models = args[++i]; break;
        case "--out": outDir = args[++i]; break;
        default: Console.Error.WriteLine($"Unknown option {args[i]}"); return 2;
    }
}
if (string.IsNullOrWhiteSpace(consent)) { Console.Error.WriteLine("--consent is required: recording without a documented consent reference is not allowed (DEP-008)."); return 2; }
if (string.IsNullOrWhiteSpace(writer) || writer.Any(char.IsWhiteSpace)) { Console.Error.WriteLine("--writer must be a pseudonymous id such as w07 (never a name)."); return 2; }
if (labels.Count == 0) { Console.Error.WriteLine("--labels is required."); return 2; }

models ??= Path.Combine(AppContext.BaseDirectory, "models");
outDir ??= Path.Combine(FindRepoRoot(), "tests", "fixtures", "trajectories", "recorded");
Directory.CreateDirectory(outDir);

var manifest = ModelVerification.LoadManifest(models);
using var runtime = new OnnxInferenceRuntime();
var tracker = new HandTracker(runtime.Load(manifest["palm-detection"]), runtime.Load(manifest["hand-landmark"]));
var provider = new UvcCameraProvider();
CameraDevice? device = null;
await foreach (var d in provider.DiscoverAsync(CancellationToken.None)) if (UvcCameraProvider.IndexOf(d) == camera) device = d;
if (device is null) { Console.Error.WriteLine($"Camera {camera} not found."); return 1; }
var caps = await provider.GetCapabilitiesAsync(device, CancellationToken.None);
var mode = caps.Modes.Where(m => m.Width <= 1280).OrderByDescending(m => m.Width * m.Height).ThenByDescending(m => m.Fps).First();
await using var session = await provider.OpenAsync(device, new CaptureRequest(mode, new AirLearning.Core.Session.StaticCameraAuthorization(true)), CancellationToken.None);

var learner = new ActiveLearnerTracker();
var pipeline = new FingertipPipeline(learner, new PinchPenSource());
var canvas = WritingCanvasTransform.FullFrame(cameraFacesWriter: true);
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

Console.WriteLine($"Recording trajectories only (no images). Consent {consent}, writer {writer}. Pinch thumb and index to draw; pause 1.5 s to finish.");
var frames = session.Frames;
foreach (var label in labels)
    for (var n = 0; n < repeat && !cts.IsCancellationRequested; n++)
    {
        Console.WriteLine($"\n>>> Write: {label}   ({n + 1}/{repeat})");
        var sm = new AirWritingStateMachine(new WritingTimings(TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(1500), TimeSpan.FromSeconds(1)));
        sm.Kind = label.StartsWith("number:", StringComparison.Ordinal) ? AttemptKind.Number : AttemptKind.Character;
        AttemptSnapshot? done = null;
        sm.RecognitionRequested += (_, a) => done = a;
        sm.Start(true); sm.CameraStarted(); sm.LearnerSelected(); sm.RegionConfirmed();
        while (done is null && !cts.IsCancellationRequested)
        {
            var frame = await frames.ReadAsync(cts.Token);
            HandTrackingResult result;
            using (frame) result = tracker.Process(frame);
            if (learner.Status is LearnerStatus.None or LearnerStatus.Lost or LearnerStatus.NeedsSelection) learner.TryAutoSelect(result);
            var f = pipeline.Process(result, default);
            var tip = f.Fingertip;
            var pen = tip?.Pen.State switch { PenState.Down => PenInput.Down, PenState.Up => PenInput.Up, _ => PenInput.Unknown };
            var li = f.Learner.Status == LearnerStatus.Locked ? LearnerInput.Locked : f.Learner.Status == LearnerStatus.Ambiguous ? LearnerInput.Ambiguous : LearnerInput.Lost;
            sm.Observe(new FingertipInput(result.Timestamp, tip is null ? null : canvas.ToCanvas(tip.Position), tip?.Confidence ?? 0, pen, li, result.FrameSequence));
            sm.Tick(result.Timestamp);
            Console.Write($"\r  learner {f.Learner.Status,-10} pen {tip?.Pen.State,-7} strokes {sm.Strokes.Count}   ");
        }
        if (done is null) break;
        var path = Path.Combine(outDir, $"{Sanitize(label)}-{writer}-{DateTime.UtcNow:yyyyMMddHHmmss}-{n}.json");
        File.WriteAllText(path, ToJson(done, label), new UTF8Encoding(false));
        Console.WriteLine($"\n  saved {Path.GetFileName(path)} ({done.RawStrokes.Count} strokes)");
    }
return 0;

string ToJson(AttemptSnapshot a, string label)
{
    var t0 = a.RawStrokes.SelectMany(s => s).Select(p => p.Timestamp.Microseconds).DefaultIfEmpty(0).Min();
    var strokes = a.RawStrokes.Select(s => s.Select(p => new[] { Math.Round(p.Position.X, 5), Math.Round(p.Position.Y, 5), Math.Round((p.Timestamp.Microseconds - t0) / 1000.0, 1) }).ToList()).ToList();
    return JsonSerializer.Serialize(new { source = "recorded", consentRef = consent, writerId = writer, handedness, script, label, strokes },
        new JsonSerializerOptions { WriteIndented = true });
}

static string Sanitize(string s) => new(s.Select(c => char.IsLetterOrDigit(c) || c is '.' or '-' ? c : '_').ToArray());

static string FindRepoRoot()
{
    var d = new DirectoryInfo(AppContext.BaseDirectory);
    while (d is not null && !File.Exists(Path.Combine(d.FullName, "AirLearning.sln"))) d = d.Parent;
    return d?.FullName ?? Directory.GetCurrentDirectory();
}
