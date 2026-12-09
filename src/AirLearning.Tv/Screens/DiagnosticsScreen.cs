using System.Text;
using AirLearning.Tv.Navigation;
using AirLearning.Tv.Ui;
using Tizen.NUI;
using Tizen.NUI.BaseComponents;
using Timer = Tizen.NUI.Timer;

namespace AirLearning.Tv.Screens;

/// <summary>
/// Diagnostics (T177): frame rate, dropped frames, latency percentiles per stage, a memory trend,
/// recognition outcome counts and the speech/content state. It shows aggregates only: no images,
/// positions or anything a child wrote (FR-091). Open it with the Info key (or F1). Back closes it.
/// </summary>
internal sealed class DiagnosticsScreen : Screen
{
    private readonly AppServices _services;
    private readonly TextLabel _left;
    private readonly TextLabel _right;
    private readonly Timer _refresh = new(1000);
    private readonly List<long> _memory = new();

    public DiagnosticsScreen(AppServices services)
    {
        _services = services;
        BackgroundColor = new Color(0.03f, 0.04f, 0.06f, 0.96f);
        var title = Widgets.Label("Diagnostics (aggregates only)", Theme.Heading, Theme.Accent, wrap: false);
        title.Position = new Position(80, 50);
        Add(title);
        _left = Widgets.Label("", 28);
        _left.Position = new Position(80, 140);
        _left.Size = new Size(860, 880);
        _left.FontFamily = "monospace";
        Add(_left);
        _right = Widgets.Label("", 28);
        _right.Position = new Position(980, 140);
        _right.Size = new Size(860, 880);
        _right.FontFamily = "monospace";
        Add(_right);
        _refresh.Tick += (_, _) => { Update(); return true; };
        Update();
        _refresh.Start();
    }

    private void Update()
    {
        var snap = _services.Diagnostics.Snapshot();
        _memory.Add(snap.ManagedMemoryBytes);
        if (_memory.Count > 600) _memory.RemoveAt(0);

        var l = new StringBuilder();
        var stats = _services.ActiveCapture?.Stats;
        l.AppendLine($"Camera     {(_services.Session.CaptureActive ? "on" : "off")}  {_services.ActiveDevice?.Name ?? ""}");
        if (stats is { } s) l.AppendLine($"Frames     {s.Fps:0.0} fps   delivered {s.Delivered}   dropped {s.Dropped}");
        l.AppendLine();
        l.AppendLine("Latency (ms)        n     p50    p95    p99");
        foreach (var (stage, lat) in snap.Latencies.OrderBy(k => k.Key))
            l.AppendLine($"{stage,-18} {lat.Count,5} {lat.P50,7:0} {lat.P95,6:0} {lat.P99,6:0}");
        l.AppendLine();
        var mb = snap.ManagedMemoryBytes / 1048576.0;
        var trend = _memory.Count >= 10 ? (_memory[^1] - _memory[0]) / 1048576.0 / (_memory.Count / 3600.0) : 0;
        l.AppendLine($"Managed memory  {mb:0.0} MB   trend {trend:+0.0;-0.0} MB/h ({_memory.Count} s)");
        _left.Text = l.ToString();

        var r = new StringBuilder();
        r.AppendLine("Events");
        foreach (var (kind, n) in snap.EventCounts.OrderBy(k => k.Key.ToString())) r.AppendLine($"  {kind,-24} {n}");
        r.AppendLine();
        r.AppendLine("Counters");
        foreach (var (name, n) in snap.Counters.OrderBy(k => k.Key)) r.AppendLine($"  {name,-24} {n}");
        r.AppendLine();
        r.AppendLine("Content");
        foreach (var p in _services.Learning.Registry.Active) r.AppendLine($"  {p.PackageId} {p.Version} {(p.Review.IsApproved ? "approved" : "DRAFT preview")}");
        r.AppendLine($"TTS voices  {string.Join(", ", _services.Learning.TtsVoices.Take(8))}");
        _right.Text = r.ToString();
    }

    public override bool OnRemoteKey(string keyName, bool down)
    {
        if (!down && RemoteKeys.IsBack(keyName)) { _ = Navigator.PopAsync(); return true; }
        return true; // modal: nothing reaches the screen below
    }

    public override Task OnClosingAsync()
    {
        _refresh.Stop();
        return Task.CompletedTask;
    }
}
