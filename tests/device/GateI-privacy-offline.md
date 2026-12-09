# Gate I — Privacy and offline on hardware (V13–V15)

**Status**: protocol written. Execution is BLOCKED until the TV is available (DEP-002).
**Automated counterparts** (must pass first): PersistenceAuditTests, CompanionSecurityContractTests, OfflineResourceTests, DiagnosticsPrivacyTests, ManifestPrivilegeTests, PhraseToneTests.

## V13 — Offline
1. Unplug the router's WAN cable, or block internet on the router. Keep the TV and the companion PC on the same LAN.
2. Run a full session: English letters, Hindi letters, numbers 0–100.
3. PASS if recognition, glyphs, captions, speech (recorded audio, or TTS where allowed) and animations all work, with no error dialogs.

## V14 — Network capture
1. On the companion PC, run Wireshark on the LAN interface during a 10-minute session (filter `host <TV-IP>`).
2. PASS if:
   - the only traffic is TLS between the TV and the companion port (default 47800);
   - no TV traffic goes to any internet address;
   - no unencrypted frames are visible.
3. From a third device, try `curl -k https://<companion>:47800/session`. Expected: HTTP 401 with no body.
4. Bind check on the companion: `netstat -an | findstr 47800` must show only loopback and private-LAN addresses (no 0.0.0.0).

## V15 — Storage inspection
1. **TV**: `sdb shell` → `ls -laR /opt/usr/home/owner/apps_rw/org.pxrair.airlearning/data/`.
   - Expected: only preference files with parent settings. No images, .pxr, trajectories or audio.
2. **Companion**: the app data folder (`%APPDATA%/PxrAirCompanion` or as configured) should contain only the companion config, the certificate and pairings.
   - Search the disk for files modified during the session: `dir /s /o-d` on the companion folder. No frames or landmarks may appear.
3. **Camera stop**: press Blue (stop camera).
   - The camera LED on the webcam must go off within 1 s.
   - The companion console prints "capture stopped".
4. **Microphone**: confirm the TV never shows a microphone-in-use indicator during the session.

## Record
| Item | Result | Evidence |
|------|--------|----------|
| Offline full session | | video |
| Packet capture: only TV↔companion TLS | | pcap summary |
| Unauthorized curl → 401, empty body | | screenshot |
| Companion bind addresses | | netstat output |
| TV data dir contents | | listing |
| Companion data dir contents | | listing |
| Camera LED off after Stop | | video |
