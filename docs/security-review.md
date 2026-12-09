# Companion security review (T201)

**Scope**:
- the companion server (`src/AirLearning.Companion`);
- the TV client (`src/AirLearning.Capture/Companion`);
- secret storage (`ISecretStore`).

**Method**: code review plus the automated tests listed below. **Date**: 2026-12-09. **Reviewer**: engineering (AI-assisted). This needs owner sign-off before release (T204).
It is **not** a substitute for an independent penetration test; that is recommended before international distribution.

## Threat model
- **Assets**: live camera video of a child, the pairing secret, and the companion private key.
- **Attackers**:
  - another device on the same LAN, including a guest on home Wi-Fi;
  - a device on the internet (should have no reach at all);
  - a malicious "companion" impersonating the real one;
  - local malware on the companion PC (out of scope beyond file permissions).

## Controls and verdicts
| Area | Control | Evidence | Verdict |
|------|---------|----------|---------|
| Transport | Only `wss://` with a self-signed RSA-2048 certificate. **Fixed in T201:** TLS restricted explicitly to 1.2/1.3 (was OS default). | `CompanionServer.RunAsync` | OK |
| Server authentication | The TV pins the companion's SHA-256 certificate fingerprint learned during pairing. Any other certificate is refused. | `CertificatePinning`, `CompanionReconnectTests` (impostor refused) | OK |
| Pairing | Commit–reveal exchange; a 6-digit SAS is compared by a human on both screens. One pairing at a time, a timeout, and a lockout after failures. | `CompanionAuthTests`, `PairingStateMachines` | OK. SAS guessing gives 10⁻⁶ per attempt, and the lockout stops repeated tries. |
| Client authentication | Session token `ts.nonce.HMAC-SHA256(secret, …)`, compared in constant time. | `SessionToken`, `CompanionAuthTests` | OK |
| Token replay | ±60 s timestamp window plus a nonce replay cache, pruned after 2 minutes. | `SessionTokenVerifier`, tests | OK. The cache is in memory: after a companion restart, a token captured in the last 60 s could be replayed once. Capture requires breaking TLS, so the risk is accepted. |
| Network exposure | Binds only loopback and private-LAN IPv4 addresses (never 0.0.0.0). A peer filter allows only RFC 1918, link-local, ULA and loopback. CGNAT (100.64/10) and public addresses are refused. | `LanFilter`, `CompanionSecurityContractTests` | OK. Limitation: an IPv6 global-unicast-only LAN is not supported. |
| Unauthorized stream access | `/session` requires a valid token for a paired TV, otherwise it closes before any frame is sent. | `CompanionSecurityContractTests` | OK |
| Secret storage (companion) | **Fixed in T201:** `companion.pfx` and `pairings.json` are now owner-only on Windows too (protected DACL, current user only). Before, they were 0600 on Unix only and inherited ACLs on Windows. | `CompanionSecretFileTests` | OK |
| Secret storage (TV) | Tizen SecureRepository is preferred; the fallback is an AES-GCM encrypted app-private file. | `TizenSecretStore`, `EncryptedFileSecretStore` | SecureRepository availability is **unverified on TV** (capability matrix). |
| Data minimization | Frames are not recorded; diagnostics are opt-in and hold aggregates only, no images. | `PersistenceAuditTests`, `DiagnosticsPrivacyTests` | OK |
| Revocation | TV: Settings → "Forget companion" deletes the secret. Companion: `ClearPairings`. | `ParentSettingsScreen` | OK (companion `--unpair-all` forgets every TV) |

## Open recommendations (not blocking engineering, review before release)
1. An independent penetration test of the pairing and session endpoints.
2. Store the companion private key with OS key protection (Windows DPAPI or CNG key container, Linux keyring) instead of an owner-only PFX file.
3. Persist the replay cache across restarts, or reject tokens older than the companion's start time.
4. Verify on the target TV that SecureRepository exists (Gate A/C) and record the result in the capability matrix.
