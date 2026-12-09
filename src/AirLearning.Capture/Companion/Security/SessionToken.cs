using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace AirLearning.Capture.Companion.Security;

/// <summary>
/// Session token: "{unixSeconds}.{nonceB64url}.{hmacB64url}" with HMAC-SHA256(secret, "pxr-session|ts|nonce").
/// Sent in the Authorization header ("PXR {token}") of the /session upgrade request.
/// </summary>
public static class SessionToken
{
    public static readonly TimeSpan Skew = TimeSpan.FromSeconds(60);

    public static string Create(byte[] secret, DateTimeOffset now, byte[]? nonce = null)
    {
        nonce ??= PairingCrypto.RandomBytes(16);
        var ts = now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var n = B64(nonce);
        return $"{ts}.{n}.{B64(Mac(secret, ts, n))}";
    }

    internal static byte[] Mac(byte[] secret, string ts, string nonce)
    {
        using var h = new HMACSHA256(secret);
        return h.ComputeHash(Encoding.ASCII.GetBytes($"pxr-session|{ts}|{nonce}"));
    }

    internal static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static byte[] FromB64(string s)
    {
        s = s.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight(s.Length + (4 - s.Length % 4) % 4, '='));
    }
}

public enum TokenVerdict { Valid, Malformed, BadSignature, Expired, Replayed }

/// <summary>Verifies session tokens on the companion: HMAC, ±60 s timestamp, and a nonce replay cache.</summary>
public sealed class SessionTokenVerifier
{
    private readonly Func<DateTimeOffset> _clock;
    private readonly Dictionary<string, DateTimeOffset> _seen = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    public SessionTokenVerifier(Func<DateTimeOffset>? clock = null) => _clock = clock ?? (() => DateTimeOffset.UtcNow);

    public TokenVerdict Verify(string? token, byte[] secret)
    {
        if (string.IsNullOrEmpty(token)) return TokenVerdict.Malformed;
        var parts = token!.Split('.');
        if (parts.Length != 3 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var unix))
            return TokenVerdict.Malformed;
        byte[] mac;
        try { mac = SessionToken.FromB64(parts[2]); } catch (FormatException) { return TokenVerdict.Malformed; }
        if (!PairingCrypto.FixedTimeEquals(mac, SessionToken.Mac(secret, parts[0], parts[1]))) return TokenVerdict.BadSignature;

        var now = _clock();
        var ts = DateTimeOffset.FromUnixTimeSeconds(unix);
        if (ts < now - SessionToken.Skew || ts > now + SessionToken.Skew) return TokenVerdict.Expired;

        lock (_gate)
        {
            foreach (var k in _seen.Where(kv => kv.Value < now - SessionToken.Skew - SessionToken.Skew).Select(kv => kv.Key).ToList())
                _seen.Remove(k);
            if (_seen.ContainsKey(parts[1])) return TokenVerdict.Replayed;
            _seen[parts[1]] = ts;
        }
        return TokenVerdict.Valid;
    }
}
