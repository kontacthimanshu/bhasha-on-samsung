using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AirLearning.Core.Settings;

/// <summary>JSON form of <see cref="ParentConfiguration"/> with a guard against secret material (FR-088, R10).</summary>
public static class SettingsSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly Regex SecretName = new("secret|token|password|passphrase|privatekey|pairingkey", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static string ToJson(ParentConfiguration configuration)
    {
        var json = JsonSerializer.Serialize(configuration.Normalized(), Options);
        GuardNoSecrets(json);
        return json;
    }

    /// <summary>Parses stored settings; unreadable data yields defaults (never a crash at start-up).</summary>
    public static ParentConfiguration FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new ParentConfiguration();
        try
        {
            var cfg = JsonSerializer.Deserialize<ParentConfiguration>(json!, Options) ?? new ParentConfiguration();
            // Settings written before the finger-fold pen had Pinch only as the old default: move them to the new default once.
            if (!HasProperty(json!, "penRevision") && cfg.PenMechanism == PenMechanism.Pinch)
                cfg = cfg with { PenMechanism = PenMechanism.FingerFold };
            return cfg.Normalized() with { PenRevision = ParentConfiguration.CurrentPenRevision };
        }
        catch (JsonException)
        {
            return new ParentConfiguration();
        }
    }

    private static bool HasProperty(string json, string name)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty(name, out _);
    }

    /// <summary>Throws when any property name looks like secret material.</summary>
    public static void GuardNoSecrets(string json)
    {
        using var doc = JsonDocument.Parse(json);
        Walk(doc.RootElement, "");
    }

    private static void Walk(JsonElement e, string path)
    {
        if (e.ValueKind == JsonValueKind.Object)
            foreach (var p in e.EnumerateObject())
            {
                if (SecretName.IsMatch(p.Name))
                    throw new InvalidOperationException($"Settings must not contain secret material ('{path}{p.Name}'). Use ISecretStore.");
                Walk(p.Value, path + p.Name + ".");
            }
        else if (e.ValueKind == JsonValueKind.Array)
            foreach (var item in e.EnumerateArray()) Walk(item, path);
    }
}
