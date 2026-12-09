using System.Security.Cryptography;
using System.Text;
using AirLearning.Core.Diagnostics;
using AirLearning.Core.Settings;
using Tizen.Applications;
using Tizen.Security.SecureRepository;

namespace AirLearning.Tizen.Settings;

/// <summary>
/// Pairing-secret storage (T050, research.md R10): Tizen SecureRepository (key-manager) when it works on
/// this TV, otherwise <see cref="EncryptedFileSecretStore"/> in the app's private data directory.
/// The chosen backend is reported to diagnostics and shown in Settings → Diagnostics.
/// </summary>
public sealed class TizenSecretStore : ISecretStore
{
    private readonly ISecretStore? _fallback;

    public TizenSecretStore(IDiagnosticsSink? diagnostics = null)
    {
        if (ProbeSecureRepository())
        {
            BackendId = "secure-repository";
        }
        else
        {
            var data = Application.Current.DirectoryInfo.Data;
            _fallback = new EncryptedFileSecretStore(Path.Combine(data, "secrets"), LoadOrCreateMasterKey(data));
            BackendId = _fallback.BackendId;
        }
        diagnostics?.Record(new DiagnosticEvent(DiagnosticEventKind.SecretStoreBackend, BackendId));
    }

    public string BackendId { get; }

    private static bool ProbeSecureRepository()
    {
        const string probe = "pxr.probe";
        try
        {
            try { Manager.RemoveAlias(probe); } catch (Exception) { /* not present */ }
            DataManager.Save(probe, new byte[] { 1, 2, 3 }, new Policy());
            var back = DataManager.Get(probe, null);
            Manager.RemoveAlias(probe);
            return back is { Length: 3 } && back[2] == 3;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static byte[] LoadOrCreateMasterKey(string dataDir)
    {
        var path = Path.Combine(dataDir, ".pxr-store-key");
        if (File.Exists(path))
        {
            var k = File.ReadAllBytes(path);
            if (k.Length == 64) return k;
        }
        var key = new byte[64];
        RandomNumberGenerator.Fill(key);
        File.WriteAllBytes(path, key);
        return key;
    }

    private static string Alias(string key)
    {
        var sb = new StringBuilder("pxr.");
        foreach (var c in key) sb.Append(char.IsLetterOrDigit(c) || c == '.' ? c : '_');
        return sb.ToString();
    }

    public bool TryGet(string key, out byte[] secret)
    {
        if (_fallback is not null) return _fallback.TryGet(key, out secret);
        try
        {
            secret = DataManager.Get(Alias(key), null);
            return secret is { Length: > 0 };
        }
        catch (Exception)
        {
            secret = Array.Empty<byte>();
            return false;
        }
    }

    public void Set(string key, ReadOnlySpan<byte> secret)
    {
        if (_fallback is not null) { _fallback.Set(key, secret); return; }
        try { Manager.RemoveAlias(Alias(key)); } catch (Exception) { /* not present */ }
        DataManager.Save(Alias(key), secret.ToArray(), new Policy());
    }

    public void Remove(string key)
    {
        if (_fallback is not null) { _fallback.Remove(key); return; }
        try { Manager.RemoveAlias(Alias(key)); } catch (Exception) { /* not present */ }
    }
}
