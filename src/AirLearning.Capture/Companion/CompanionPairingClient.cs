using System.Net.WebSockets;
using AirLearning.Capture.Companion.Protocol;
using AirLearning.Capture.Companion.Security;
using AirLearning.Core.Settings;

namespace AirLearning.Capture.Companion;

/// <summary>Outcome of a successful pairing; the secret is already in <see cref="ISecretStore"/>.</summary>
public sealed record PairingOutcome(PairedCompanion Companion);

/// <summary>
/// TV side of pairing (contracts/companion-protocol.md → Pairing). The certificate seen during the TLS
/// handshake is recorded (not trusted); trust comes only from the parent comparing the 6-digit SAS.
/// </summary>
public sealed class CompanionPairingClient
{
    private readonly ISecretStore _secrets;

    public CompanionPairingClient(ISecretStore secrets) => _secrets = secrets;

    /// <param name="showSasAndAskParent">Shows the SAS on the TV; returns true for "Numbers match".</param>
    public async Task<PairingOutcome> PairAsync(string host, int port, Func<string, CancellationToken, Task<bool>> showSasAndAskParent, CancellationToken ct)
    {
        byte[]? fpSeen = null;
        using var ws = new ClientWebSocket();
        ws.Options.RemoteCertificateValidationCallback = (_, cert, _, _) =>
        {
            if (cert is null) return false;
            fpSeen = CertificatePinning.Fingerprint(cert);
            return true; // recorded, verified by the SAS comparison below
        };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TvPairing.Timeout);
        var t = timeout.Token;
        try
        {
            await ws.ConnectAsync(new Uri($"wss://{host}:{port}/pair"), t).ConfigureAwait(false);
        }
        catch (WebSocketException e)
        {
            throw new PairingAbortedException($"Could not reach the companion at {host}:{port}. ({e.Message})");
        }
        if (fpSeen is null) throw new PairingAbortedException("No certificate was presented.");

        var pairing = new TvPairing(fpSeen);
        try
        {
            await WebSocketMessaging.SendAsync(ws, pairing.Start(), t).ConfigureAwait(false);
            var nonce = await Expect<PairNonceMessage>(ws, t).ConfigureAwait(false);
            await WebSocketMessaging.SendAsync(ws, pairing.OnNonce(nonce), t).ConfigureAwait(false);

            // The parent compares while the companion operator does the same.
            var remoteTask = Expect<PairConfirmMessage>(ws, t);
            var accepted = await showSasAndAskParent(pairing.Sas!, t).ConfigureAwait(false);
            await WebSocketMessaging.SendAsync(ws, pairing.LocalConfirm(accepted), t).ConfigureAwait(false);
            if (!accepted)
                throw new PairingAbortedException("The numbers did not match. Someone may be intercepting the connection; pairing was cancelled.");
            pairing.OnRemoteConfirm(await remoteTask.ConfigureAwait(false));
            var complete = await Expect<PairCompleteMessage>(ws, t).ConfigureAwait(false);
            var (secret, companionId, pinned) = pairing.OnComplete(complete);

            _secrets.Set(SecretKeys.CompanionPairing(companionId), secret);
            Array.Clear(secret, 0, secret.Length);
            await WebSocketMessaging.CloseQuietlyAsync(ws, WebSocketCloseStatus.NormalClosure, "paired").ConfigureAwait(false);
            return new PairingOutcome(new PairedCompanion(CertificatePinning.ToHex(pinned), "Companion", companionId, host, port));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new PairingAbortedException("Pairing timed out after 2 minutes.");
        }
    }

    private static async Task<T> Expect<T>(WebSocket ws, CancellationToken ct) where T : CompanionMessage
    {
        var m = await WebSocketMessaging.ReceiveAsync(ws, ct).ConfigureAwait(false);
        return m switch
        {
            T ok => ok,
            ErrorMessage e => throw new PairingAbortedException(e.Code == ErrorMessage.PairingLocked
                ? "Pairing is locked on the companion after repeated failures. Wait 5 minutes and try again."
                : $"The companion cancelled pairing: {e.Message}"),
            null => throw new PairingAbortedException("The companion closed the connection."),
            _ => throw new PairingAbortedException($"Unexpected message {m.Type}."),
        };
    }
}
