namespace AirLearning.Core.Settings;

/// <summary>Persists <see cref="ParentConfiguration"/> only (never secrets, frames or child data).</summary>
public interface ISettingsStore
{
    /// <summary>Returns stored settings, or defaults when nothing is stored.</summary>
    ParentConfiguration Load();
    void Save(ParentConfiguration configuration);
}

/// <summary>Protected storage for secrets such as the companion pairing secret (research.md R10).</summary>
public interface ISecretStore
{
    /// <summary>"secure-repository" or "app-private-encrypted".</summary>
    string BackendId { get; }
    bool TryGet(string key, out byte[] secret);
    void Set(string key, ReadOnlySpan<byte> secret);
    void Remove(string key);
}

public static class SecretKeys
{
    public static string CompanionPairing(string companionId) => "companion.pairing." + companionId;
}
