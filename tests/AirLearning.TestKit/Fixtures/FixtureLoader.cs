using System.Text.Json;
using AirLearning.Core.Primitives;
using AirLearning.Writing.Model;

namespace AirLearning.TestKit.Fixtures;

public enum FixtureSource { Recorded, Synthetic }

/// <summary>A labelled trajectory fixture (format: tests/fixtures/README.md).</summary>
public sealed record TrajectoryFixture(
    string Path,
    FixtureSource Source,
    string? ConsentRef,
    string WriterId,
    string Handedness,
    string Script,
    string Label,
    IReadOnlyList<IReadOnlyList<TrajectoryPoint>> Strokes);

/// <summary>Loads trajectory fixtures (T035). Fixtures without a valid <c>source</c> label are rejected.</summary>
public static class FixtureLoader
{
    public static string FixturesRoot
    {
        get
        {
            var dir = AppContext.BaseDirectory;
            while (dir is not null && !Directory.Exists(System.IO.Path.Combine(dir, "tests", "fixtures")))
                dir = System.IO.Path.GetDirectoryName(dir);
            return dir is null ? throw new DirectoryNotFoundException("tests/fixtures not found") : System.IO.Path.Combine(dir, "tests", "fixtures");
        }
    }

    public static TrajectoryFixture Parse(string json, string path = "<inline>")
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("source", out var src) || src.ValueKind != JsonValueKind.String)
            throw new InvalidDataException($"{path}: fixture has no 'source' label (recorded|synthetic).");
        var source = src.GetString() switch
        {
            "recorded" => FixtureSource.Recorded,
            "synthetic" => FixtureSource.Synthetic,
            var other => throw new InvalidDataException($"{path}: unknown source '{other}'."),
        };
        string? consent = root.TryGetProperty("consentRef", out var c) ? c.GetString() : null;
        if (source == FixtureSource.Recorded && string.IsNullOrWhiteSpace(consent))
            throw new InvalidDataException($"{path}: recorded fixtures require a consentRef (DEP-008).");

        var strokes = new List<IReadOnlyList<TrajectoryPoint>>();
        long seq = 0;
        foreach (var s in root.GetProperty("strokes").EnumerateArray())
        {
            var pts = new List<TrajectoryPoint>();
            foreach (var p in s.EnumerateArray())
            {
                var x = p[0].GetDouble();
                var y = p[1].GetDouble();
                var tMs = p[2].GetDouble();
                pts.Add(new TrajectoryPoint(new Point2(x, y), MonotonicTimestamp.FromMilliseconds(tMs), 1.0, false, PointProvenance.Raw, ++seq));
            }
            strokes.Add(pts);
        }
        return new TrajectoryFixture(path, source, consent,
            root.TryGetProperty("writerId", out var w) ? w.GetString() ?? "unknown" : "unknown",
            root.TryGetProperty("handedness", out var h) ? h.GetString() ?? "unknown" : "unknown",
            root.GetProperty("script").GetString()!,
            root.GetProperty("label").GetString()!,
            strokes);
    }

    public static IEnumerable<TrajectoryFixture> LoadAll(string relativeDir)
    {
        var dir = System.IO.Path.Combine(FixturesRoot, relativeDir);
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in Directory.GetFiles(dir, "*.json", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            yield return Parse(File.ReadAllText(f), f);
    }
}
