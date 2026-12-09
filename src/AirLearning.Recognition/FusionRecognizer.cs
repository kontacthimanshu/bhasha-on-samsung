using AirLearning.Core.Primitives;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Raster;
using AirLearning.Recognition.Stroke;
using AirLearning.Recognition.Templates;

namespace AirLearning.Recognition;

/// <summary>
/// The character recognizer (T100, FR-039–FR-045). It fuses three kinds of evidence:
/// - $P point-cloud similarity, from stroke and temporal geometry, with a bounded rotation search;
/// - k-NN on PXR raster features of the learner's character canvas;
/// - optional script structural rules.
/// The result is ranked candidates with a fused score. Accepted only when top ≥ acceptMin and the
/// top-two margin ≥ marginMin; otherwise Uncertain, Unknown or Incomplete. Nothing is forced into a
/// class. There is no input for the expected lesson answer.
/// </summary>
public sealed class FusionRecognizer : IRecognizer
{
    private readonly PointCloudRecognizer _points;
    private readonly RasterKnnRecognizer _raster;
    private readonly IStructuralRules? _rules;
    private readonly Writing.Rasterization.CharacterRasterizer _rasterizer;
    private readonly Dictionary<string, int> _group = new(StringComparer.Ordinal);

    public FusionRecognizer(PointCloudRecognizer points, RasterKnnRecognizer raster, Writing.Rasterization.CharacterRasterizer rasterizer,
        IStructuralRules? rules = null, IReadOnlyList<IReadOnlyList<string>>? confusionGroups = null)
    {
        _points = points;
        _raster = raster;
        _rasterizer = rasterizer;
        _rules = rules;
        var g = 0;
        foreach (var group in confusionGroups ?? Array.Empty<IReadOnlyList<string>>())
        {
            foreach (var id in group) _group[id] = g;
            g++;
        }
    }

    public static FusionRecognizer FromTemplates(TemplateSet templates, Writing.Rasterization.CharacterRasterizer rasterizer, IStructuralRules? rules = null,
        IReadOnlyList<IReadOnlyList<string>>? confusionGroups = null) =>
        new(templates.BuildPointCloud(), templates.BuildRaster(rasterizer), rasterizer, rules, confusionGroups);

    public static FusionRecognizer FromPack(IScriptPack pack, Writing.Rasterization.CharacterRasterizer rasterizer, TemplateSet? templates = null) =>
        FromTemplates(templates ?? new TemplateSet(pack.Definition.ScriptId, "pack", pack.Templates), rasterizer, pack.Rules, pack.ConfusionGroups);

    public string RecognizerId => "fusion-pointcloud-rasterknn";

    public RecognitionResult Recognize(RecognitionInput input, RecognitionProfile profile)
    {
        var strokes = input.Strokes.SelectMany(s => s.Segments()).ToList();
        var points = strokes.Sum(s => s.Count);
        var all = strokes.SelectMany(s => s).ToList();
        var extent = all.Count == 0 ? 0 : Math.Max(all.Max(p => p.X) - all.Min(p => p.X), all.Max(p => p.Y) - all.Min(p => p.Y));
        if (points < profile.MinPoints || extent < profile.MinInkExtent)
            return new RecognitionResult(RecognitionOutcome.Incomplete, Array.Empty<RecognitionCandidate>(), null, null,
                profile.AcceptMin, profile.MarginMin, input.AttemptGeneration, points < profile.MinPoints ? "too-few-points" : "too-small");

        var pc = _points.Score(strokes, profile.OrientationToleranceDeg).ToDictionary(x => x.SymbolId, x => x.Score);
        var rs = RasterScores(input, strokes, profile.OrientationToleranceDeg);
        var ids = pc.Keys.Union(rs.Keys).Where(id => input.Script.Find(id) is not null).ToList();
        var w = profile.Weights;
        var prelim = ids.Select(id => Candidate(id, input.Script, pc, rs, null, w)).OrderByDescending(c => c.Score).ToList();

        IReadOnlyDictionary<string, double>? structural = null;
        if (_rules is not null && w.Structural > 0)
        {
            structural = _rules.Score(input, prelim);
            prelim = ids.Select(id => Candidate(id, input.Script, pc, rs, structural, w)).ToList();
        }
        var ranked = prelim.OrderByDescending(c => c.Score).ThenBy(c => c.SymbolId, StringComparer.Ordinal).ToList();

        if (ranked.Count == 0 || ranked[0].Score < profile.AcceptMin)
            return new RecognitionResult(RecognitionOutcome.Unknown, ranked, null, null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration, "below-accept-min");
        var margin = ranked.Count > 1 ? ranked[0].Score - ranked[1].Score : ranked[0].Score;
        if (margin < profile.MarginMin)
            return new RecognitionResult(RecognitionOutcome.Uncertain, ranked, null, null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration, "low-margin");
        var rival = ranked.Skip(1).FirstOrDefault(c => SameGroup(ranked[0].SymbolId, c.SymbolId));
        if (rival is not null && ranked[0].Score - rival.Score < profile.ConfusionMargin && !StructurallySeparated(ranked[0], rival))
            return new RecognitionResult(RecognitionOutcome.Uncertain, ranked, null, null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration, "confusable-shapes");
        var top = ranked[0];
        return new RecognitionResult(RecognitionOutcome.Accepted, ranked,
            new RecognizedCharacter(input.Script.ScriptId, top.SymbolId, top.Unicode), null, profile.AcceptMin, profile.MarginMin, input.AttemptGeneration);
    }

    private bool SameGroup(string a, string b) => _group.TryGetValue(a, out var ga) && _group.TryGetValue(b, out var gb) && ga == gb;

    /// <summary>Structural evidence decides a confusable pair only when it clearly favours the leader.</summary>
    private static bool StructurallySeparated(RecognitionCandidate top, RecognitionCandidate second) =>
        top.Evidence.TryGetValue("structural", out var a) && second.Evidence.TryGetValue("structural", out var b) && a - b >= 0.5;

    /// <summary>
    /// Raster evidence: the learner's PXR canvas at 0°, plus canvases re-rasterized from the strokes
    /// rotated by ±tolerance/2 and ±tolerance about the centroid. Each symbol keeps its best score.
    /// Rotations beyond the tolerance are never tried (FR-041).
    /// </summary>
    private Dictionary<string, double> RasterScores(RecognitionInput input, IReadOnlyList<IReadOnlyList<Point2>> strokes, double toleranceDeg)
    {
        var best = _raster.Score(RasterFeatures.Vector(input.Canvas.Binary)).ToDictionary(x => x.SymbolId, x => x.Score);
        if (toleranceDeg <= 0) return best;
        var all = strokes.SelectMany(s => s).ToList();
        var cx = all.Average(p => p.X);
        var cy = all.Average(p => p.Y);
        foreach (var deg in new[] { -toleranceDeg, -toleranceDeg / 2, toleranceDeg / 2, toleranceDeg })
        {
            var a = deg * Math.PI / 180;
            var cos = Math.Cos(a); var sin = Math.Sin(a);
            var rotated = strokes.Select(s => (IReadOnlyList<IReadOnlyList<Point2>>)new[]
                { (IReadOnlyList<Point2>)s.Select(p => new Point2(cx + (p.X - cx) * cos - (p.Y - cy) * sin, cy + (p.X - cx) * sin + (p.Y - cy) * cos)).ToList() }).ToList();
            using var canvas = _rasterizer.Rasterize(rotated);
            foreach (var (id, score) in _raster.Score(RasterFeatures.Vector(canvas.Binary)))
                if (!best.TryGetValue(id, out var cur) || score > cur) best[id] = score;
        }
        return best;
    }

    private static RecognitionCandidate Candidate(string id, ScriptDefinition script, IReadOnlyDictionary<string, double> pc,
        IReadOnlyDictionary<string, double> rs, IReadOnlyDictionary<string, double>? st, FusionWeights w)
    {
        var p = pc.TryGetValue(id, out var a) ? a : 0;
        var r = rs.TryGetValue(id, out var b) ? b : 0;
        var evidence = new Dictionary<string, double> { ["pointCloud"] = p, ["raster"] = r };
        double sum = w.PointCloud * p + w.Raster * r, weights = w.PointCloud + w.Raster;
        if (st is not null && st.TryGetValue(id, out var s))
        {
            evidence["structural"] = s;
            sum += w.Structural * s;
            weights += w.Structural;
        }
        return new RecognitionCandidate(id, script.Find(id)!.Unicode, weights > 0 ? sum / weights : 0, evidence);
    }
}
