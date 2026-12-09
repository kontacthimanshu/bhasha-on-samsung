# Contract: TV ↔ Companion Protocol (v1)

**Feature**: [../spec.md](../spec.md) | **Research**: [../research.md](../research.md) R2, R10

The companion is an optional local device used when the TV cannot provide decoded camera pixels
to the app (R2). It must satisfy FR-012, FR-087, FR-091 and Principle XIX.

## Roles

- **Companion (server)**: acquires frames (UVC webcam or DSLR via HDMI-UVC), converts them to PXR,
  runs hand tracking, and serves one authenticated TV client.
- **TV app (client)**: initiates pairing and the connection, renders the preview, and runs the
  writing state machine, recognition and feedback.

## Pairing (one-time per TV/companion pair)

1. The parent opens *Settings → Camera → Pair companion* on the TV. The TV discovers companions by
   manual IP entry (mDNS optional later) and connects to `wss://<host>:<port>/pair`.
   The TV records the SHA-256 fingerprint of the certificate presented in this TLS handshake as
   `fpSeen`. It does **not** trust that certificate yet.
2. **Commit**: the TV generates a 32-byte random `nTV` and sends `PairCommit{C = SHA-256("pxr-pair-commit" ‖ nTV)}`.
3. **Respond**: the companion generates a 32-byte random `nC` and sends `PairNonce{nC}`. It must
   send `nC` only after it has received `C`.
4. **Reveal**: the TV sends `PairReveal{nTV}`. The companion recomputes `C` and aborts the pairing
   on a mismatch.
5. **Short authentication string**: each side computes
   `SAS = uint32_be(SHA-256("pxr-pair-sas" ‖ fp ‖ nTV ‖ nC)[0..4]) mod 1 000 000`, formatted as 6
   digits.
   - The TV uses `fp = fpSeen`; the companion uses `fp` = its own certificate fingerprint.
   - Both show the SAS. The TV shows it on screen; the companion shows it on its display or
     console.
6. **Confirm**: the parent checks that the two numbers match and confirms on **both** devices (OK
   on the TV remote; Enter/button on the companion). If they differ, the parent rejects, both
   sides abort, and the TV shows a possible-interception warning.
7. After both sides confirm, the companion sends `PairComplete{pairingSecret (32 bytes), companionId}`
   over the same TLS channel.
   - The TV pins `fpSeen` and stores the pairing secret in protected storage (research.md R10:
     SecureRepository, falling back to app-private storage). The secret is never placed in
     `ParentConfiguration`.
8. A pairing attempt expires after 120 s. After 3 rejected or aborted attempts, the companion
   blocks new pairing attempts for 5 minutes.

**Security property**: an active man-in-the-middle must present its own certificate, so the SAS
shown on the TV (computed from the attacker's fingerprint) matches the companion's only with
probability about 10⁻⁶. The commitment prevents the attacker from choosing nonces after seeing
the other side's, which would let it grind for a match. No secret is derived from a low-entropy
code, so offline brute force does not apply.

## Session connection

`wss://<host>:<port>/session`. TLS is required, and the TV validates the certificate **by pinned
fingerprint only**. Before upgrading, the companion verifies an HMAC token (pairing secret,
timestamp ± 60 s, nonce). It rejects with HTTP 401 and closes, sending no frames, if:
- the token is invalid;
- the request did not come from a private LAN address (RFC 1918 / link-local);
- another TV session is already active.

**There is no fallback** to plaintext or unpinned TLS (FR-091).

## Messages

These are binary WebSocket frames. The header is 1 byte type + 4 bytes length; JSON is used for
control messages and raw bytes for media.

| Type | Direction | Payload | Notes |
|------|-----------|---------|-------|
| `PairCommit` | C→S | `{c}` (32 bytes) | `/pair` only; step 2 |
| `PairNonce` | S→C | `{nC}` (32 bytes) | `/pair` only; sent only after `PairCommit` |
| `PairReveal` | C→S | `{nTV}` (32 bytes) | `/pair` only; the companion verifies the commitment |
| `PairConfirm` | both | `{accepted:bool}` | `/pair` only; the parent's SAS comparison result |
| `PairComplete` | S→C | `{pairingSecret, companionId}` | `/pair` only; sent after both sides accept |
| `Hello` | C→S | `{protocol:1, appVersion, tvCapabilities}` | |
| `Capabilities` | S→C | `{cameras:[CameraDevice + modes], capturePath}` | |
| `SelectCamera` | C→S | `{cameraId, mode, mirror}` | Capture starts only after this (authorization is on the TV) |
| `CaptureState` | S→C | `{active:bool, negotiatedMode, reason?}` | Drives the TV camera indicator |
| `PreviewFrame` | S→C | `{seq, ts}` + JPEG bytes | Preview only; may be dropped; quality/size configurable |
| `Observations` | S→C | `{seq, ts, hands:[{trackId, landmarks[21], handedness, conf}]}` | Sent for every tracked frame, including frames whose preview was dropped |
| `Stats` | S→C | `{fps, dropped, latencyMs:{capture,pxr,track}}` | Aggregates only |
| `StopCapture` | C→S | `{}` | The companion stops acquisition **immediately** and releases buffers |
| `Ping`/`Pong` | both | `{ts}` | Clock-offset estimation for NFR-004 latency measurement |
| `Error` | S→C | `{code, message}` | e.g. `CameraDisconnected`, `Overloaded` |

## Rules

- The companion never writes frames, PXR matrices, landmarks or images to disk, and never sends
  them anywhere other than the paired TV session.
- `seq` is shared by `PreviewFrame` and `Observations`. The TV draws trail points for frame `seq`
  using the same `DisplayTransform` that rendered preview `seq` (alignment, FR-021).
- Back-pressure: the companion keeps at most 2 unsent preview frames and drops the oldest.
  Observations are never queued more than 5 deep (older ones are dropped and counted).
- When the TV session closes, the companion stops capture within 500 ms.
- Versioning: `protocol` is an integer. A mismatch causes `Error{code:"ProtocolVersion"}` and the
  connection closes.

## Contract tests

- Unauthenticated, expired-token, wrong-fingerprint and non-LAN connections are rejected and no
  media bytes are sent.
- Pairing: an incorrect commitment reveal aborts; a SAS computed with a different certificate
  fingerprint differs (MITM simulation); `PairNonce` is never sent before `PairCommit`;
  `PairComplete` is never sent before both confirmations; 3 aborted attempts trigger the 5-minute
  lockout; a replayed session token (same nonce) is rejected.
- `StopCapture` → no `PreviewFrame` after 500 ms.
- Network loss mid-stroke → the TV state machine enters `StrokeSuspended` / `RecoverableError` and
  no bridging line is drawn.
- `seq` is monotonic; dropped previews still deliver observations.
