using AirLearning.Core.Primitives;
using AirLearning.Languages.English;
using AirLearning.Recognition;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Raster;
using AirLearning.Recognition.Stroke;
using AirLearning.TestKit.Fakes;
using AirLearning.Vision.Preprocessing;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;
using AirLearning.Writing.Reconstruction;
using BenchmarkDotNet.Attributes;
using Pxr.Core;

namespace AirLearning.Benchmarks;

/// <summary>
/// Hot-path micro-benchmarks (T178). Run with: dotnet run -c Release --project tests/AirLearning.Benchmarks.
/// These measure x64 desktop speed, which is a relative regression signal only. TV timings come from Gate I (V16).
/// </summary>
[MemoryDiagnoser]
public class PxrBenchmarks
{
    private PxrMatrix _frame = null!;

    [GlobalSetup]
    public void Setup()
    {
        _frame = PxrMatrix.Allocate(1280, 720, PixelFormat.Rgb24);
        var rng = new Random(1);
        for (var y = 0; y < 720; y++) rng.NextBytes(_frame.GetWritableRow(y));
        _frame.Freeze();
    }

    [Benchmark(Description = "PxrMatrix allocate+fill 1280x720 RGB")]
    public void AllocateAndFill()
    {
        using var m = PxrMatrix.Allocate(1280, 720, PixelFormat.Rgb24);
        for (var y = 0; y < 720; y++) _frame.GetRow(y).CopyTo(m.GetWritableRow(y));
    }

    [Benchmark(Description = "PxrMatrix row scan (sum) 1280x720")]
    public long RowScan()
    {
        long sum = 0;
        for (var y = 0; y < 720; y++) foreach (var b in _frame.GetRow(y)) sum += b;
        return sum;
    }

    [GlobalCleanup] public void Cleanup() => _frame.Dispose();
}

[MemoryDiagnoser]
public class VisionBenchmarks
{
    private PxrMatrix _frame = null!;
    private readonly float[] _palm = new float[192 * 192 * 3];
    private readonly float[] _landmark = new float[224 * 224 * 3];

    [GlobalSetup]
    public void Setup()
    {
        _frame = PxrMatrix.Allocate(1280, 720, PixelFormat.Rgb24);
        _frame.Freeze();
    }

    [Benchmark(Description = "FramePreprocessor letterbox 1280x720 → 192²")]
    public void Letterbox() => FramePreprocessor.WarpToTensor(_frame, Affine2D.LetterboxToFrame(1280, 720, 192), _palm, 192);

    [Benchmark(Description = "FramePreprocessor rotated crop → 224²")]
    public void Crop() => FramePreprocessor.WarpToTensor(_frame, Affine2D.CropToFrame(new Point2(640, 360), 300, 0.3, 224), _landmark, 224);

    [GlobalCleanup] public void Cleanup() => _frame.Dispose();
}

[MemoryDiagnoser]
public class RecognitionBenchmarks
{
    private readonly CharacterRasterizer _rasterizer = new();
    private IReadOnlyList<WritingStroke> _strokes = null!;
    private IReadOnlyList<IReadOnlyList<Point2>> _points = null!;
    private PointCloudRecognizer _pc = null!;
    private RasterKnnRecognizer _knn = null!;
    private double[] _features = null!;
    private FusionRecognizer _fusion = null!;
    private EnglishScriptPack _english = null!;

    [GlobalSetup]
    public void Setup()
    {
        // A two-stroke "A"-like synthetic drawing (engineering input only).
        var raw = new SyntheticTrajectoryBuilder { Jitter = 0.003 }
            .Stroke((0.2, 0.9), (0.5, 0.1), (0.8, 0.9)).Stroke((0.32, 0.6), (0.68, 0.6)).BuildRaw();
        _strokes = new StrokeReconstructor().Reconstruct(raw);
        _points = _strokes.SelectMany(s => s.Segments()).ToList();
        _english = new EnglishScriptPack();
        _fusion = _english.CreateRecognizer(_rasterizer);
        _pc = new PointCloudRecognizer();
        _knn = new RasterKnnRecognizer(_rasterizer);
        foreach (var t in _english.TemplateSet.Templates)
        {
            var strokes = t.Strokes.Select(s => (IReadOnlyList<Point2>)s.Select(p => new Point2(p.X, p.Y)).ToList()).ToList();
            _pc.AddTemplate(t.SymbolId, strokes);
            _knn.AddTemplate(t.SymbolId, strokes);
        }
        using var canvas = _rasterizer.Rasterize(_strokes);
        _features = RasterFeatures.Vector(canvas.Binary);
    }

    [Benchmark(Description = "CharacterRasterizer 64² canvas")]
    public void Rasterize() { using var c = _rasterizer.Rasterize(_strokes); }

    [Benchmark(Description = "PointCloudRecognizer ($P, 87 templates, ±15°)")]
    public object PointCloud() => _pc.Score(_points, 15);

    [Benchmark(Description = "RasterKnnRecognizer (87 templates)")]
    public object RasterKnn() => _knn.Score(_features);

    [Benchmark(Description = "FusionRecognizer end-to-end (English)")]
    public RecognitionResult Fusion()
    {
        using var canvas = _rasterizer.Rasterize(_strokes);
        return _fusion.Recognize(new RecognitionInput(canvas, _strokes, _english.Definition, 1), EnglishScriptPack.Profile);
    }
}

[MemoryDiagnoser]
public class PalmDecodeBenchmarks
{
    private readonly float[] _boxes = new float[AirLearning.Vision.Tracking.PalmDecoder.AnchorCount * AirLearning.Vision.Tracking.PalmDecoder.Regressors];
    private readonly float[] _scores = new float[AirLearning.Vision.Tracking.PalmDecoder.AnchorCount];

    [GlobalSetup]
    public void Setup()
    {
        var rng = new Random(3);
        for (var i = 0; i < _scores.Length; i++) _scores[i] = (float)(rng.NextDouble() * 8 - 10); // mostly background
        for (var i = 0; i < 6; i++) _scores[rng.Next(_scores.Length)] = 4; // a few palms
        for (var i = 0; i < _boxes.Length; i++) _boxes[i] = (float)(rng.NextDouble() * 20 - 10);
    }

    [Benchmark(Description = "PalmDecoder.Decode (2016 anchors)")]
    public int Decode() => AirLearning.Vision.Tracking.PalmDecoder.Decode(_boxes, _scores, 0.5).Count;
}
