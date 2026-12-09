using System.Text.Json;
using AirLearning.Core.Diagnostics;

namespace AirLearning.Core.Settings;

/// <summary>
/// Parent settings as a single JSON file in an app-private directory. The companion and tools use it,
/// and so does the persistence audit (T163). The TV uses Tizen Preference with the same serializer.
/// </summary>
public sealed class FileSettingsStore : ISettingsStore
{
    public const string FileName = "settings.json";
    private readonly string _path;
    public FileSettingsStore(string directory) { Directory.CreateDirectory(directory); _path = Path.Combine(directory, FileName); }

    public ParentConfiguration Load() => SettingsSerializer.FromJson(File.Exists(_path) ? File.ReadAllText(_path) : null);
    public void Save(ParentConfiguration configuration) => File.WriteAllText(_path, SettingsSerializer.ToJson(configuration));
}

/// <summary>
/// Writes the AGGREGATE diagnostics snapshot, and only when the parent opted in (FR-091). The file
/// holds latency summaries, counters and short event codes. It never holds coordinates, images or text.
/// </summary>
public static class DiagnosticsExport
{
    public const string FileName = "diagnostics.json";

    public static string? Write(string directory, DiagnosticsSnapshot snapshot, bool optedIn)
    {
        if (!optedIn) return null;
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, FileName);
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            latencies = snapshot.Latencies.ToDictionary(k => k.Key, k => k.Value),
            counters = snapshot.Counters,
            events = snapshot.EventCounts.ToDictionary(k => k.Key.ToString(), k => k.Value),
            recent = snapshot.RecentEvents.Select(e => new { kind = e.Kind.ToString(), code = e.Code, value = e.Value }),
            snapshot.ManagedMemoryBytes,
        }));
        return path;
    }
}
