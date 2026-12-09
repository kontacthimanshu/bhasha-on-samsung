using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using AirLearning.Capture.Companion.Security;

namespace AirLearning.Companion.Server;

/// <summary>A TV paired with this companion. The secret authenticates /session tokens.</summary>
public sealed record PairedTv(string Label, string SecretBase64, DateTimeOffset PairedAt);

/// <summary>
/// Persistent companion state in its private config directory: a self-signed TLS certificate,
/// the companion id and paired TVs. Frames, images and landmarks are never written here (or anywhere).
/// </summary>
public sealed class CompanionConfig
{
    private readonly string _dir;
    private readonly object _gate = new();
    private List<PairedTv> _pairings;

    private CompanionConfig(string dir, X509Certificate2 cert, string companionId, List<PairedTv> pairings)
    {
        _dir = dir;
        Certificate = cert;
        CompanionId = companionId;
        _pairings = pairings;
    }

    public X509Certificate2 Certificate { get; }
    public string CompanionId { get; }
    public byte[] Fingerprint => CertificatePinning.Fingerprint(Certificate);
    public string FingerprintHex => CertificatePinning.ToHex(Fingerprint);

    public IReadOnlyList<PairedTv> Pairings { get { lock (_gate) return _pairings.ToList(); } }

    public static string DefaultDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PxrAirLearning", "companion-config");

    public static CompanionConfig LoadOrCreate(string dir)
    {
        Directory.CreateDirectory(dir);
        var certPath = Path.Combine(dir, "companion.pfx");
        X509Certificate2 cert;
        if (File.Exists(certPath))
        {
            cert = new X509Certificate2(File.ReadAllBytes(certPath), (string?)null, X509KeyStorageFlags.Exportable);
            RestrictToOwner(certPath); // tighten files written by older versions
        }
        else
        {
            using var rsa = RSA.Create(2048);
            var req = new CertificateRequest("CN=PXR Air Learning Companion", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
            req.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, false));
            using var created = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(5));
            var pfx = created.Export(X509ContentType.Pfx);
            File.WriteAllBytes(certPath, pfx);
            RestrictToOwner(certPath);
            cert = new X509Certificate2(pfx, (string?)null, X509KeyStorageFlags.Exportable);
        }

        var idPath = Path.Combine(dir, "companion-id");
        if (!File.Exists(idPath)) File.WriteAllText(idPath, Guid.NewGuid().ToString("N"));
        var id = File.ReadAllText(idPath).Trim();

        var pairPath = Path.Combine(dir, "pairings.json");
        var pairings = File.Exists(pairPath)
            ? JsonSerializer.Deserialize<List<PairedTv>>(File.ReadAllText(pairPath)) ?? new()
            : new List<PairedTv>();
        return new CompanionConfig(dir, cert, id, pairings);
    }

    public void AddPairing(byte[] secret, string label)
    {
        lock (_gate)
        {
            _pairings.Add(new PairedTv(label, Convert.ToBase64String(secret), DateTimeOffset.UtcNow));
            var path = Path.Combine(_dir, "pairings.json");
            File.WriteAllText(path, JsonSerializer.Serialize(_pairings));
            RestrictToOwner(path);
        }
    }

    public void ClearPairings()
    {
        lock (_gate)
        {
            _pairings = new List<PairedTv>();
            File.Delete(Path.Combine(_dir, "pairings.json"));
        }
    }

    /// <summary>
    /// Makes a secret file (private key, pairing secrets) readable only by the current user (T201).
    /// - Unix: mode 0600.
    /// - Windows: inherited ACEs are removed and only the current user gets full control.
    /// </summary>
    internal static void RestrictToOwner(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            return;
        }
        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User!;
        var acl = new System.Security.AccessControl.FileSecurity();
        acl.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        acl.SetOwner(user);
        acl.AddAccessRule(new System.Security.AccessControl.FileSystemAccessRule(user,
            System.Security.AccessControl.FileSystemRights.FullControl, System.Security.AccessControl.AccessControlType.Allow));
        new FileInfo(path).SetAccessControl(acl);
    }
}
