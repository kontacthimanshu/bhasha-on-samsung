using AirLearning.Capture.Companion.Protocol;
using AirLearning.Capture.Companion.Security;

namespace AirLearning.Capture.Tests;

/// <summary>T039 — pairing and session authentication (contracts/companion-protocol.md).</summary>
public class CompanionAuthTests
{
    private static readonly byte[] CompanionFp = PairingCrypto.Sha256(new byte[] { 1, 2, 3 });
    private static readonly byte[] AttackerFp = PairingCrypto.Sha256(new byte[] { 6, 6, 6 });

    private sealed class Clock
    {
        public DateTimeOffset Now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public Func<DateTimeOffset> Func => () => Now;
    }

    private static (TvPairing tv, CompanionPairing comp) RunToSas(byte[] tvSeesFp, Clock? clock = null, PairingLockout? lockout = null)
    {
        clock ??= new Clock();
        var tv = new TvPairing(tvSeesFp, clock.Func);
        var comp = new CompanionPairing(CompanionFp, "comp-1", lockout ?? new PairingLockout(clock.Func), clock.Func);
        var nonce = comp.OnCommit(tv.Start());
        comp.OnReveal(tv.OnNonce(nonce));
        return (tv, comp);
    }

    [Fact]
    public void HonestPairing_SasMatches_AndSecretIsIssuedAfterBothConfirm()
    {
        var (tv, comp) = RunToSas(CompanionFp);
        Assert.Equal(tv.Sas, comp.Sas);
        Assert.Matches("^[0-9]{6}$", tv.Sas!);

        comp.OnRemoteConfirm(tv.LocalConfirm(true));
        Assert.Null(comp.TryComplete()); // companion operator has not confirmed yet
        tv.OnRemoteConfirm(comp.LocalConfirm(true));
        var complete = comp.TryComplete();
        Assert.NotNull(complete);
        var (secret, id, pinned) = tv.OnComplete(complete!);
        Assert.Equal(32, secret.Length);
        Assert.Equal("comp-1", id);
        Assert.Equal(CompanionFp, pinned);
        Assert.Null(comp.TryComplete()); // only once
    }

    [Fact]
    public void Mitm_DifferentFingerprint_ProducesDifferentSas()
    {
        var (tv, comp) = RunToSas(AttackerFp);
        Assert.NotEqual(tv.Sas, comp.Sas);
    }

    [Fact]
    public void WrongReveal_Aborts()
    {
        var comp = new CompanionPairing(CompanionFp, "c", new PairingLockout());
        comp.OnCommit(new PairCommitMessage(PairingCrypto.Commitment(new byte[32])));
        Assert.Throws<PairingAbortedException>(() => comp.OnReveal(new PairRevealMessage(Enumerable.Repeat((byte)1, 32).ToArray())));
        Assert.Equal(PairingState.Aborted, comp.State);
    }

    [Fact]
    public void NonceIsNeverSentBeforeCommit_RevealBeforeCommitAborts()
    {
        var comp = new CompanionPairing(CompanionFp, "c", new PairingLockout());
        Assert.Throws<PairingAbortedException>(() => comp.OnReveal(new PairRevealMessage(new byte[32])));
        Assert.Throws<PairingAbortedException>(() => comp.OnCommit(new PairCommitMessage(new byte[32])));
    }

    [Fact]
    public void PairComplete_NeverPrecedesBothConfirmations()
    {
        var (tv, comp) = RunToSas(CompanionFp);
        Assert.Null(comp.TryComplete());
        comp.LocalConfirm(true);
        Assert.Null(comp.TryComplete());
        var forged = new PairCompleteMessage(new byte[32], "x");
        Assert.Throws<PairingAbortedException>(() => tv.OnComplete(forged));
    }

    [Fact]
    public void Rejection_OnEitherSide_AbortsWithoutSecret()
    {
        var (tv, comp) = RunToSas(AttackerFp);
        var reject = tv.LocalConfirm(false);
        Assert.Throws<PairingAbortedException>(() => comp.OnRemoteConfirm(reject));
        Assert.Null(comp.TryComplete());
        Assert.Null(comp.IssuedSecret);
    }

    [Fact]
    public void PairingExpires_After120Seconds()
    {
        var clock = new Clock();
        var (_, comp) = RunToSas(CompanionFp, clock);
        clock.Now += TimeSpan.FromSeconds(121);
        Assert.Throws<PairingAbortedException>(() => comp.LocalConfirm(true));
        Assert.Equal(PairingState.Expired, comp.State);
    }

    [Fact]
    public void ThreeAborts_LockPairingForFiveMinutes()
    {
        var clock = new Clock();
        var lockout = new PairingLockout(clock.Func);
        for (var i = 0; i < 3; i++)
        {
            var comp = new CompanionPairing(CompanionFp, "c", lockout, clock.Func);
            comp.OnCommit(new PairCommitMessage(new byte[32]));
            Assert.Throws<PairingAbortedException>(() => comp.OnReveal(new PairRevealMessage(new byte[32])));
        }
        Assert.True(lockout.IsLocked);
        Assert.Throws<PairingAbortedException>(() => new CompanionPairing(CompanionFp, "c", lockout, clock.Func));
        clock.Now += TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(1);
        Assert.False(lockout.IsLocked);
        _ = new CompanionPairing(CompanionFp, "c", lockout, clock.Func);
    }

    [Fact]
    public void SessionToken_ValidOnce_ReplayRejected()
    {
        var clock = new Clock();
        var secret = PairingCrypto.RandomBytes(32);
        var verifier = new SessionTokenVerifier(clock.Func);
        var token = SessionToken.Create(secret, clock.Now);
        Assert.Equal(TokenVerdict.Valid, verifier.Verify(token, secret));
        Assert.Equal(TokenVerdict.Replayed, verifier.Verify(token, secret));
    }

    [Fact]
    public void SessionToken_TimestampOutside60s_IsExpired()
    {
        var clock = new Clock();
        var secret = PairingCrypto.RandomBytes(32);
        var verifier = new SessionTokenVerifier(clock.Func);
        Assert.Equal(TokenVerdict.Expired, verifier.Verify(SessionToken.Create(secret, clock.Now - TimeSpan.FromSeconds(61)), secret));
        Assert.Equal(TokenVerdict.Expired, verifier.Verify(SessionToken.Create(secret, clock.Now + TimeSpan.FromSeconds(61)), secret));
        Assert.Equal(TokenVerdict.Valid, verifier.Verify(SessionToken.Create(secret, clock.Now - TimeSpan.FromSeconds(59)), secret));
    }

    [Fact]
    public void SessionToken_WrongSecretOrGarbage_IsRejected()
    {
        var clock = new Clock();
        var verifier = new SessionTokenVerifier(clock.Func);
        var token = SessionToken.Create(PairingCrypto.RandomBytes(32), clock.Now);
        Assert.Equal(TokenVerdict.BadSignature, verifier.Verify(token, PairingCrypto.RandomBytes(32)));
        Assert.Equal(TokenVerdict.Malformed, verifier.Verify("nonsense", new byte[32]));
        Assert.Equal(TokenVerdict.Malformed, verifier.Verify(null, new byte[32]));
    }

    [Fact]
    public void PinnedFingerprint_Mismatch_IsRejected()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var req = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=a", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        using var certA = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var certB = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(2));
        var pin = CertificatePinning.ToHex(CertificatePinning.Fingerprint(certA));
        Assert.True(CertificatePinning.Matches(certA, pin));
        Assert.False(CertificatePinning.Matches(certB, pin));
        Assert.False(CertificatePinning.Matches(null, pin));
    }
}
