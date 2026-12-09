# Capability Matrix (Principle IV)

Every claim about what works on a TV, camera or capture configuration is recorded here with
evidence. **Untested** means nobody has verified it on physical hardware. Simulator, emulator
or synthetic results are never recorded as Verified (constitution §4.5).

## Build environment

| Item | Value |
|------|-------|
| .NET SDK (dev machine) | 10.0.302 / 11.0.100 |
| Tizen build SDK | Tizen.NET.Sdk 1.2.1 (MSBuild SDK from NuGet) |
| TizenFX | Tizen.NET 11.0.0.18033 (resolved implicitly), API set per TFM |
| TV target framework | `tizen80` = TizenFX **API 8 = Tizen platform 6.5** (manifest `api-version="6.5"`), so it runs on 2022+ TVs. TFM to platform: tizen90 = API9 = Tizen 7.0, tizen10.0 = API10 = Tizen 8.0 |
| Domain libraries | `netstandard2.1;net8.0` |

## Hardware evidence

| TV model | Firmware | Tizen | .NET | Camera | Capture path | Capability | Status | Date | Tester | Evidence |
|----------|----------|-------|------|--------|--------------|------------|--------|------|--------|----------|
| _pending DEP-002_ | | | | | Direct (Tizen.Multimedia.Camera) | Camera enumeration (V1) | Untested | | | |
| _pending DEP-002_ | | | | USB webcam | Companion (UVC) | Live preview on TV (V2) | Untested | | | |
| _pending DEP-002_ | | | | DSLR + HDMI-UVC adapter | Companion (HDMI-UVC) | Live preview on TV (V3) | Untested | | | |
| QA75Q60CAKXXL (Q60C, 2023) | T-NKLCUABC-008002032.0 | **8.0** (`sdb capability` platform_version, 2026-12-09; firmware-upgraded from launch 7.0) | | — | — | .tpk install + NUI launch (V5) | Untested | | | |
| _pending DEP-002_ | | | | — | — | Remote keys incl. Play/Pause, OK-hold (V5) | Untested | | | |
| _pending DEP-002_ | | | | — | — | SecureRepository availability | Untested | | | |
| _pending DEP-002_ | | | | — | — | TTS voices en/hi | Untested | | | |
| _pending DEP-002_ | | | | — | — | Tracking + trail p95 latency (V6/V7) | Untested | | | |
| _pending DEP-002_ | | | | — | — | Devanagari shaping with bundled Noto Sans Devanagari (Gate F) | Untested | | | |
| _pending DEP-002_ | | | | — | — | Recorded audio playback (Tizen.Multimedia.Player) (Gate H) | Untested | | | |
| _pending DEP-002_ | | | | webcam | Companion | 60-min soak, heap/RSS slope ≤ 5 MB/h (Gate I, V16) | Untested | | | |
| _pending DEP-002_ | | | | webcam | Companion | Fault recovery: unplug, network loss, impostor, Home (V17) | Untested | | | |
| _pending DEP-002_ | | | | webcam | Companion | Offline operation, no outbound traffic (Gate I privacy) | Untested | | | |
| _pending DEP-002_ | | | | webcam | Companion | All six modes, pen alternatives, parent settings (V18) | Untested | | | |
| _pending DEP-002_ | | | | webcam | Companion | Tracking reliability across lighting/skin tone/background (V20) | Untested | | | |

## Gate status

| Gate | Scope | Protocol | Automated evidence (engineering only) | Hardware status |
|------|-------|----------|----------------------------------------|-----------------|
| A | Camera acquisition | `tests/device/GateA-camera-acquisition.md` | Capture.Tests (fake provider, companion protocol, auth) | BLOCKED: DEP-002 |
| B | PXR integration | `tests/device/GateB-pxr-integration.md` | Pxr.Tests (lossless round trip on synthetic frames) | BLOCKED: DEP-001 (the existing PXR spec/codec) |
| C | NUI live rendering | `tests/device/GateC-nui-live-rendering.md` | TV app builds (tizen80) | BLOCKED: DEP-002 |
| D | Tracking and trail | `tests/device/GateD-tracking-and-trail.md` | Vision.Tests, Writing.Tests | BLOCKED: DEP-002 |
| E | English | `tests/device/GateE-english.md` | `docs/evaluation/english-latest.md` (synthetic) | BLOCKED: DEP-002, DEP-008 |
| F | Hindi | `tests/device/GateF-hindi.md` | `docs/evaluation/hindi-latest.md` (synthetic) | BLOCKED: DEP-002, DEP-003, DEP-008 |
| G | Numbers | `tests/device/GateG-numbers.md` | `docs/evaluation/numbers-latest.md` (synthetic), AllNumberValuesTests | BLOCKED: DEP-002, DEP-008 |
| H | Feedback | `tests/device/GateH-feedback.md` | Education.Tests | BLOCKED: DEP-002, DEP-007 |
| I | Privacy, offline, performance, recovery | `GateI-privacy-offline.md`, `GateI-performance.md` | Core/Capture/Education privacy and overload tests | BLOCKED: DEP-002 |

## Declared supported configuration (provisional)
This is a **declaration of intent, not a verified claim**. It becomes Verified only after Gates A–I pass on hardware.
- **TV**: Samsung Tizen TV with Tizen 6.5+ (2022+ models), Developer Mode enabled. The owner's TV is a **QA75Q60CAKXXL** (75" Q60C QLED, 2023, India). Firmware **T-NKLCUABC-008002032.0** (About This TV, recorded 2026-12-09). `sdb capability` reports **platform_version 8.0** (2026-12-09, DEP-002 confirmed). sdb connects from the PC over Wi-Fi with Developer Mode Host PC IP set to the PC's Wi-Fi address.
- **Capture**: a USB UVC webcam (720p30 or better) on a companion PC (Windows 10/11 x64 or Linux x64, .NET 8) on the same LAN. Direct TV camera use is optional and untested.
- **DSLR**: through an HDMI-to-USB (UVC) capture adapter on the companion, with clean HDMI output enabled on the camera. Native DSLR USB is not assumed (Principle II).
- **Network**: the same LAN; no internet needed at runtime.

## Known limitations
- Recognition accuracy has been measured only on SYNTHETIC trajectories derived from templates. Real-child accuracy is unknown until authorized recordings exist (DEP-008).
- The content packages (EN/HI/numbers) are DRAFTS awaiting educator and native-speaker review (DEP-003). Release builds refuse to activate them; Debug builds show them as a labelled development preview.
- No recorded audio yet (DEP-007). Speech uses on-device TTS where the TV offers en/hi voices, otherwise text only.
- Availability of the TV's direct camera API and of SecureRepository on TV is unverified.
