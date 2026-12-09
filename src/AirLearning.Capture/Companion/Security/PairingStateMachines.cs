using AirLearning.Capture.Companion.Protocol;

namespace AirLearning.Capture.Companion.Security;

public enum PairingState { Idle, Committed, NonceSent, Revealed, AwaitingConfirmations, Completed, Aborted, Expired }

public sealed class PairingAbortedException : Exception
{
    public PairingAbortedException(string message) : base(message) { }
}

/// <summary>
/// Tracks aborted pairing attempts on the companion: 3 aborts → new attempts blocked for 5 minutes.
/// </summary>
public sealed class PairingLockout
{
    private readonly Func<DateTimeOffset> _clock;
    private readonly List<DateTimeOffset> _aborts = new();
    private DateTimeOffset? _lockedUntil;

    public PairingLockout(Func<DateTimeOffset>? clock = null) => _clock = clock ?? (() => DateTimeOffset.UtcNow);

    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(5);
    public const int MaxAborts = 3;

    public bool IsLocked
    {
        get
        {
            if (_lockedUntil is { } until && _clock() < until) return true;
            if (_lockedUntil is not null) { _lockedUntil = null; _aborts.Clear(); }
            return false;
        }
    }

    public void RecordAbort()
    {
        _aborts.Add(_clock());
        if (_aborts.Count >= MaxAborts) _lockedUntil = _clock() + LockDuration;
    }

    public void RecordSuccess() => _aborts.Clear();
}

/// <summary>Companion (server) side of commit-then-reveal numeric-comparison pairing.</summary>
public sealed class CompanionPairing
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(120);

    private readonly byte[] _ownFingerprint;
    private readonly Func<DateTimeOffset> _clock;
    private readonly PairingLockout _lockout;
    private readonly string _companionId;
    private readonly DateTimeOffset _started;
    private byte[]? _commit;
    private byte[]? _nC;
    private bool? _localAccepted;
    private bool? _remoteAccepted;

    public CompanionPairing(byte[] ownFingerprint, string companionId, PairingLockout lockout, Func<DateTimeOffset>? clock = null)
    {
        _ownFingerprint = ownFingerprint;
        _companionId = companionId;
        _lockout = lockout;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _started = _clock();
        if (_lockout.IsLocked) { State = PairingState.Aborted; throw new PairingAbortedException("Pairing is locked after repeated failures; try again in 5 minutes."); }
    }

    public PairingState State { get; private set; } = PairingState.Idle;
    public string? Sas { get; private set; }
    public byte[]? IssuedSecret { get; private set; }

    public PairNonceMessage OnCommit(PairCommitMessage commit)
    {
        Guard(PairingState.Idle);
        if (commit.C is not { Length: 32 }) Abort("Invalid commitment.");
        _commit = commit.C;
        State = PairingState.Committed;
        _nC = PairingCrypto.RandomBytes(PairingCrypto.NonceSize);
        State = PairingState.NonceSent;
        return new PairNonceMessage(_nC);
    }

    public void OnReveal(PairRevealMessage reveal)
    {
        Guard(PairingState.NonceSent);
        if (reveal.NTv is not { Length: PairingCrypto.NonceSize } ||
            !PairingCrypto.FixedTimeEquals(PairingCrypto.Commitment(reveal.NTv), _commit!))
            Abort("Commitment reveal does not match.");
        Sas = PairingCrypto.Sas(_ownFingerprint, reveal.NTv, _nC!);
        State = PairingState.AwaitingConfirmations;
    }

    /// <summary>The operator's comparison on the companion. Returns the PairConfirm to send.</summary>
    public PairConfirmMessage LocalConfirm(bool accepted)
    {
        Guard(PairingState.AwaitingConfirmations);
        _localAccepted = accepted;
        if (!accepted) Abort("Operator rejected the numbers.", throwAfter: false);
        return new PairConfirmMessage(accepted);
    }

    public void OnRemoteConfirm(PairConfirmMessage confirm)
    {
        Guard(PairingState.AwaitingConfirmations);
        _remoteAccepted = confirm.Accepted;
        if (!confirm.Accepted) Abort("The TV rejected the numbers.");
    }

    /// <summary>Returns PairComplete once (and only once) both sides accepted; otherwise null.</summary>
    public PairCompleteMessage? TryComplete()
    {
        CheckExpiry();
        if (State != PairingState.AwaitingConfirmations || _localAccepted != true || _remoteAccepted != true) return null;
        IssuedSecret = PairingCrypto.RandomBytes(PairingCrypto.SecretSize);
        State = PairingState.Completed;
        _lockout.RecordSuccess();
        return new PairCompleteMessage(IssuedSecret, _companionId);
    }

    public void Cancel(string reason) { if (State is not (PairingState.Completed or PairingState.Aborted)) Abort(reason, throwAfter: false); }

    private void Guard(PairingState expected)
    {
        CheckExpiry();
        if (State != expected) Abort($"Unexpected pairing message in state {State}.");
    }

    private void CheckExpiry()
    {
        if (State is PairingState.Completed or PairingState.Aborted or PairingState.Expired) return;
        if (_clock() - _started > Timeout)
        {
            State = PairingState.Expired;
            _lockout.RecordAbort();
            throw new PairingAbortedException("Pairing expired.");
        }
    }

    private void Abort(string reason, bool throwAfter = true)
    {
        if (State != PairingState.Aborted) _lockout.RecordAbort();
        State = PairingState.Aborted;
        if (throwAfter) throw new PairingAbortedException(reason);
    }
}

/// <summary>TV (client) side of commit-then-reveal numeric-comparison pairing.</summary>
public sealed class TvPairing
{
    public static readonly TimeSpan Timeout = CompanionPairing.Timeout;

    private readonly byte[] _fpSeen;
    private readonly Func<DateTimeOffset> _clock;
    private readonly DateTimeOffset _started;
    private readonly byte[] _nTv;
    private bool? _localAccepted;
    private bool? _remoteAccepted;

    public TvPairing(byte[] fingerprintSeen, Func<DateTimeOffset>? clock = null)
    {
        _fpSeen = fingerprintSeen;
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _started = _clock();
        _nTv = PairingCrypto.RandomBytes(PairingCrypto.NonceSize);
    }

    public PairingState State { get; private set; } = PairingState.Idle;
    public string? Sas { get; private set; }
    public byte[] FingerprintSeen => _fpSeen;

    public PairCommitMessage Start()
    {
        Guard(PairingState.Idle);
        State = PairingState.Committed;
        return new PairCommitMessage(PairingCrypto.Commitment(_nTv));
    }

    public PairRevealMessage OnNonce(PairNonceMessage nonce)
    {
        Guard(PairingState.Committed);
        if (nonce.NC is not { Length: PairingCrypto.NonceSize }) Abort("Invalid companion nonce.");
        Sas = PairingCrypto.Sas(_fpSeen, _nTv, nonce.NC);
        State = PairingState.AwaitingConfirmations;
        return new PairRevealMessage(_nTv);
    }

    /// <summary>The parent's comparison on the TV ("Numbers match" / "Numbers differ").</summary>
    public PairConfirmMessage LocalConfirm(bool accepted)
    {
        Guard(PairingState.AwaitingConfirmations);
        _localAccepted = accepted;
        if (!accepted) State = PairingState.Aborted;
        return new PairConfirmMessage(accepted);
    }

    public void OnRemoteConfirm(PairConfirmMessage confirm)
    {
        Guard(PairingState.AwaitingConfirmations);
        _remoteAccepted = confirm.Accepted;
        if (!confirm.Accepted) Abort("The companion rejected the numbers.");
    }

    /// <summary>Accepts the pairing secret only after both confirmations; returns it for protected storage.</summary>
    public (byte[] Secret, string CompanionId, byte[] PinnedFingerprint) OnComplete(PairCompleteMessage complete)
    {
        Guard(PairingState.AwaitingConfirmations);
        if (_localAccepted != true || _remoteAccepted != true) Abort("PairComplete arrived before both confirmations.");
        if (complete.PairingSecret is not { Length: PairingCrypto.SecretSize }) Abort("Invalid pairing secret.");
        State = PairingState.Completed;
        return (complete.PairingSecret, complete.CompanionId, _fpSeen);
    }

    private void Guard(PairingState expected)
    {
        if (State is PairingState.Idle or PairingState.Committed or PairingState.AwaitingConfirmations && _clock() - _started > Timeout)
        {
            State = PairingState.Expired;
            throw new PairingAbortedException("Pairing expired.");
        }
        if (State != expected) Abort($"Unexpected pairing message in state {State}.");
    }

    private void Abort(string reason)
    {
        State = PairingState.Aborted;
        throw new PairingAbortedException(reason);
    }
}
