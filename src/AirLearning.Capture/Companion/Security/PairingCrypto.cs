using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace AirLearning.Capture.Companion.Security;

/// <summary>Primitives of the numeric-comparison pairing (contracts/companion-protocol.md → Pairing).</summary>
public static class PairingCrypto
{
    public const int NonceSize = 32;
    public const int SecretSize = 32;
    private static readonly byte[] CommitLabel = Encoding.ASCII.GetBytes("pxr-pair-commit");
    private static readonly byte[] SasLabel = Encoding.ASCII.GetBytes("pxr-pair-sas");

    public static byte[] RandomBytes(int count)
    {
        var b = new byte[count];
        RandomNumberGenerator.Fill(b);
        return b;
    }

    public static byte[] Sha256(params byte[][] parts)
    {
        using var sha = SHA256.Create();
        foreach (var p in parts) sha.TransformBlock(p, 0, p.Length, null, 0);
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return sha.Hash!;
    }

    /// <summary>C = SHA-256("pxr-pair-commit" ‖ nTV).</summary>
    public static byte[] Commitment(byte[] nTv) => Sha256(CommitLabel, nTv);

    /// <summary>SAS = uint32_be(SHA-256("pxr-pair-sas" ‖ fp ‖ nTV ‖ nC)[0..4]) mod 1 000 000, as 6 digits.</summary>
    public static string Sas(byte[] fingerprint, byte[] nTv, byte[] nC)
    {
        var h = Sha256(SasLabel, fingerprint, nTv, nC);
        var v = ((uint)h[0] << 24) | ((uint)h[1] << 16) | ((uint)h[2] << 8) | h[3];
        return (v % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static bool FixedTimeEquals(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) => CryptographicOperations.FixedTimeEquals(a, b);
}

/// <summary>SHA-256 certificate fingerprints and pinning (no CA trust is ever used).</summary>
public static class CertificatePinning
{
    public static byte[] Fingerprint(X509Certificate certificate) => PairingCrypto.Sha256(certificate.GetRawCertData());

    public static string ToHex(byte[] fingerprint)
    {
        var sb = new StringBuilder(fingerprint.Length * 2);
        foreach (var b in fingerprint) sb.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString();
    }

    public static byte[] FromHex(string hex)
    {
        if (hex.Length % 2 != 0) throw new FormatException("Odd-length hex.");
        var b = new byte[hex.Length / 2];
        for (var i = 0; i < b.Length; i++) b[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        return b;
    }

    /// <summary>True only when the presented certificate has exactly the pinned SHA-256 fingerprint.</summary>
    public static bool Matches(X509Certificate? certificate, string pinnedHex) =>
        certificate is not null && PairingCrypto.FixedTimeEquals(Fingerprint(certificate), FromHex(pinnedHex));
}
