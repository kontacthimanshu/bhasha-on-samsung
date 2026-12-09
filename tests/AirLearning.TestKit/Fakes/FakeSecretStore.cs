using AirLearning.Core.Settings;

namespace AirLearning.TestKit.Fakes;

/// <summary>TEST-ONLY in-memory secret store.</summary>
public sealed class FakeSecretStore : ISecretStore
{
    private readonly Dictionary<string, byte[]> _items = new();
    public string BackendId => "fake-memory";
    public bool TryGet(string key, out byte[] secret)
    {
        if (_items.TryGetValue(key, out var s)) { secret = s.ToArray(); return true; }
        secret = Array.Empty<byte>();
        return false;
    }
    public void Set(string key, ReadOnlySpan<byte> secret) => _items[key] = secret.ToArray();
    public void Remove(string key) => _items.Remove(key);
    public int Count => _items.Count;
}
