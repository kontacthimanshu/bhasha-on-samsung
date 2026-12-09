using AirLearning.Core.Primitives;
using AirLearning.Writing.Rasterization;

namespace AirLearning.Recognition.Raster;

/// <summary>
/// k-NN over PXR raster feature vectors (T098). Template canvases are rasterized with the same
/// <see cref="CharacterRasterizer"/> as the learner's drawing, so both sides are comparable.
/// </summary>
public sealed class RasterKnnRecognizer
{
    private readonly List<(string SymbolId, double[] Features)> _templates = new();
    private readonly CharacterRasterizer _rasterizer;

    public RasterKnnRecognizer(CharacterRasterizer rasterizer, int k = 1, double sigma = 1.6)
    {
        _rasterizer = rasterizer;
        K = k;
        Sigma = sigma;
    }

    public int K { get; }
    public double Sigma { get; }

    public void AddTemplate(string symbolId, IReadOnlyList<IReadOnlyList<Point2>> strokes)
    {
        using var canvas = _rasterizer.Rasterize(strokes.Select(s => (IReadOnlyList<IReadOnlyList<Point2>>)new[] { s }).ToList());
        _templates.Add((symbolId, RasterFeatures.Vector(canvas.Binary)));
    }

    public void AddTemplate(string symbolId, double[] features) => _templates.Add((symbolId, features));

    /// <summary>Per-symbol score in 0..1 from the mean of its K nearest template distances (default K = 1: the closest variant, so symbols with many variants are not penalized).</summary>
    public IReadOnlyList<(string SymbolId, double Score)> Score(double[] features)
    {
        var bySymbol = new Dictionary<string, List<double>>();
        foreach (var (id, t) in _templates)
        {
            var d = Math.Sqrt(t.Zip(features, (a, b) => (a - b) * (a - b)).Sum());
            if (!bySymbol.TryGetValue(id, out var l)) bySymbol[id] = l = new List<double>();
            l.Add(d);
        }
        return bySymbol
            .Select(kv => (kv.Key, Math.Exp(-kv.Value.OrderBy(d => d).Take(K).Average() / Sigma * 2)))
            .OrderByDescending(x => x.Item2).ThenBy(x => x.Key, StringComparer.Ordinal).ToList();
    }
}
