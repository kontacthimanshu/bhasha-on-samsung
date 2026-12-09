using System.Security.Cryptography;
using System.Text;

namespace AirLearning.Core.Settings;

/// <summary>
/// Fallback secret store (research.md R10): one file per secret in an app-private directory,
/// AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC) under a 64-byte master key from <paramref name="masterKey"/>.
/// This protects against copying the data file on its own; the platform sandbox remains the main protection,
/// which is why SecureRepository is preferred when available.
/// </summary>
public sealed class EncryptedFileSecretStore : ISecretStore
{
    private readonly string _dir;
    private readonly byte[] _encKey;
    private readonly byte[] _macKey;

    public EncryptedFileSecretStore(string directory, byte[] masterKey)
    {
        if (masterKey is not { Length: 64 }) throw new ArgumentException("Master key must be 64 bytes.", nameof(masterKey));
        _dir = directory;
        Directory.CreateDirectory(directory);
        _encKey = masterKey.AsSpan(0, 32).ToArray();
        _macKey = masterKey.AsSpan(32, 32).ToArray();
    }

    public string BackendId => "app-private-encrypted";

    private string PathFor(string key)
    {
        using var sha = SHA256.Create();
        var h = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
        return System.IO.Path.Combine(_dir, BitConverter.ToString(h, 0, 16).Replace("-", "").ToLowerInvariant() + ".sec");
    }

    public void Set(string key, ReadOnlySpan<byte> secret)
    {
        using var aes = Aes.Create();
        aes.Key = _encKey;
        aes.GenerateIV();
        byte[] cipher;
        using (var enc = aes.CreateEncryptor())
        {
            var plain = secret.ToArray();
            cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
            Array.Clear(plain, 0, plain.Length);
        }
        var body = new byte[16 + cipher.Length];
        aes.IV.CopyTo(body, 0);
        cipher.CopyTo(body, 16);
        using var hmac = new HMACSHA256(_macKey);
        var mac = hmac.ComputeHash(Concat(Encoding.UTF8.GetBytes(key), body));
        var file = new byte[body.Length + mac.Length];
        body.CopyTo(file, 0);
        mac.CopyTo(file, body.Length);
        var path = PathFor(key);
        File.WriteAllBytes(path + ".tmp", file);
        if (File.Exists(path)) File.Delete(path);
        File.Move(path + ".tmp", path);
    }

    public bool TryGet(string key, out byte[] secret)
    {
        secret = Array.Empty<byte>();
        var path = PathFor(key);
        if (!File.Exists(path)) return false;
        var file = File.ReadAllBytes(path);
        if (file.Length < 16 + 16 + 32) return false;
        var body = file.AsSpan(0, file.Length - 32).ToArray();
        using (var hmac = new HMACSHA256(_macKey))
        {
            var mac = hmac.ComputeHash(Concat(Encoding.UTF8.GetBytes(key), body));
            if (!CryptographicOperations.FixedTimeEquals(mac, file.AsSpan(file.Length - 32))) return false;
        }
        using var aes = Aes.Create();
        aes.Key = _encKey;
        aes.IV = body.AsSpan(0, 16).ToArray();
        using var dec = aes.CreateDecryptor();
        secret = dec.TransformFinalBlock(body, 16, body.Length - 16);
        return true;
    }

    public void Remove(string key)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
    }

    private static byte[] Concat(byte[] a, byte[] b)
    {
        var r = new byte[a.Length + b.Length];
        a.CopyTo(r, 0);
        b.CopyTo(r, a.Length);
        return r;
    }
}
