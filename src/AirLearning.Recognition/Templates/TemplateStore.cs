using System.Text.Json;
using AirLearning.Core.Primitives;
using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Raster;
using AirLearning.Recognition.Stroke;
using AirLearning.Writing.Rasterization;

namespace AirLearning.Recognition.Templates;

/// <summary>A versioned set of stroke templates for one script.</summary>
public sealed record TemplateSet(string ScriptId, string Version, IReadOnlyList<SymbolTemplate> Templates)
{
    public PointCloudRecognizer BuildPointCloud()
    {
        var r = new PointCloudRecognizer();
        foreach (var t in Templates) r.AddTemplate(t.SymbolId, t.Strokes);
        return r;
    }

    /// <summary>Raster templates are derived by rasterizing the stroke templates at load (never stored as images).</summary>
    public RasterKnnRecognizer BuildRaster(CharacterRasterizer rasterizer)
    {
        var r = new RasterKnnRecognizer(rasterizer);
        foreach (var t in Templates) r.AddTemplate(t.SymbolId, t.Strokes);
        return r;
    }

    public TemplateSet Merge(TemplateSet other) =>
        other.ScriptId != ScriptId ? throw new ArgumentException("Script mismatch.") : this with { Templates = Templates.Concat(other.Templates).ToList() };
}

/// <summary>
/// Loads and validates template JSON (T099):
/// <code>{ "scriptId": "Latn", "version": "1.0.0", "templates": [ { "symbolId": "latn.A", "variant": "3-stroke",
///   "strokes": [ [[x,y], ...], ... ] } ] }</code>
/// Points are in 0..1 canvas space, y down, writer's perspective.
/// </summary>
public static class TemplateStore
{
    private sealed record TemplateDto(string SymbolId, string? Variant, List<List<double[]>> Strokes);
    private sealed record SetDto(string ScriptId, string Version, List<TemplateDto> Templates);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static TemplateSet Parse(string json, ScriptDefinition? script = null)
    {
        var dto = JsonSerializer.Deserialize<SetDto>(json, Options) ?? throw new InvalidDataException("Empty template set.");
        if (string.IsNullOrWhiteSpace(dto.ScriptId)) throw new InvalidDataException("Template set has no scriptId.");
        if (string.IsNullOrWhiteSpace(dto.Version)) throw new InvalidDataException("Template set has no version.");
        var list = new List<SymbolTemplate>();
        foreach (var t in dto.Templates ?? new List<TemplateDto>())
        {
            if (script is not null && script.Find(t.SymbolId) is null)
                throw new InvalidDataException($"Template for unknown symbol '{t.SymbolId}' in script {dto.ScriptId}.");
            if (t.Strokes is null || t.Strokes.Count == 0 || t.Strokes.Any(s => s.Count == 0))
                throw new InvalidDataException($"Template '{t.SymbolId}' has an empty stroke.");
            var strokes = t.Strokes.Select(s => (IReadOnlyList<Point2>)s.Select(p =>
            {
                if (p.Length < 2 || p[0] < -0.01 || p[0] > 1.01 || p[1] < -0.01 || p[1] > 1.01)
                    throw new InvalidDataException($"Template '{t.SymbolId}' has a point outside 0..1.");
                return new Point2(p[0], p[1]);
            }).ToList()).ToList();
            list.Add(new SymbolTemplate(t.SymbolId, t.Variant ?? "default", strokes));
        }
        return new TemplateSet(dto.ScriptId, dto.Version, list);
    }

    public static TemplateSet Load(string path, ScriptDefinition? script = null) => Parse(File.ReadAllText(path), script);
}
