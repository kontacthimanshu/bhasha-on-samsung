# Quickstart & Validation Guide: PXR Air Learning Engine

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md) | **Date**: 2026-12-09

This guide explains how to build, run and **prove** the feature end-to-end. It does not cover
implementation. Each scenario names the gate and success criterion it provides evidence for.
Record every physical result in `docs/capability-matrix.md`. A result from an emulator, mock or
synthetic fixture is never recorded as a gate pass (§4.5).

## 1. Prerequisites

| Item | Notes |
|------|-------|
| .NET SDK 8 (and 6 if the TV is Tizen 9) | `dotnet --list-sdks`. The dev machine already has 10/11; install 8 alongside. |
| Tizen .NET workload / Tizen Studio + TV Extension matching the TV's Tizen version | Provides `tizen`, `sdb`, TV emulator, certificate manager (R1) |
| Samsung certificate profile | Author + distributor certificate created in Certificate Manager. **Partner-level** is required only for the direct camera path (R2). |
| Physical Samsung TV (declared model) | Developer Mode on, dev PC IP registered; record model, firmware and Tizen version (DEP-002) |
| Webcam (UVC, ≥ 720p30) | Gate A webcam configuration |
| DSLR/mirrorless with clean HDMI out + HDMI-to-USB UVC capture adapter | Gate A DSLR configuration |
| Companion device (x64/arm64 Linux or Windows, .NET 8, same LAN) | Needed unless the direct path is verified |
| PXR specification + reference vectors | **Required for Gate B** (DEP-001) |
| Reviewed content packages (`content/en`, `content/hi`, `content/numbers`) | Gate H; validated by the ContentValidator |

## 2. Build & automated tests (dev machine)

```powershell
dotnet build AirLearning.sln -c Release
dotnet test  AirLearning.sln -c Release            # all unit, property, contract and architecture tests
dotnet run --project tools/AirLearning.ContentValidator -- content/en content/hi content/numbers
dotnet run --project tests/AirLearning.Benchmarks -c Release -- --filter *Pxr* *Raster* *Recognizer*
```

**Expected**:
- All tests pass.
- The architecture tests confirm there are no dependency cycles and no `Fake*`/`Synthetic*` types
  reachable from production composition roots.
- The ContentValidator reports `Valid` for every package; any `Invalid` blocks activation.

## 3. Run the companion (when used)

```powershell
dotnet run --project src/AirLearning.Companion -c Release -- --list-cameras
dotnet run --project src/AirLearning.Companion -c Release                     # default port 47800
```

**Expected**:
- The webcam and the HDMI-UVC capture adapter are listed with their modes.
- On first TV pairing, the TV and the companion each show a 6-digit verification number (SAS).
  The parent confirms that the numbers match on both devices
  ([contracts/companion-protocol.md](./contracts/companion-protocol.md)). If they differ, reject
  the pairing: someone may be intercepting.

## 4. Build, install and launch on the TV

```powershell
dotnet build src/AirLearning.Tv -c Release        # produces the signed .tpk via the Tizen workload
sdb connect <tv-ip>
sdb devices
tizen install -n src/AirLearning.Tv/bin/Release/<tfm>/<package>.tpk -t <tv-device-name>
tizen run -p <app-id> -t <tv-device-name>
```

**Expected**: The app launches on the physical TV, shows the camera-consent screen, and performs
**no capture before consent**.

## 5. Gate validation scenarios

| # | Gate / SC | Scenario | Expected outcome / evidence |
|---|-----------|----------|-----------------------------|
| V1 | A / SC-002 | **Direct path probe**: on the TV, try enumerating cameras with the declared privileges | Record success, or the exact error/privilege refusal, in the capability matrix. A refusal is a valid finding, not a failure to hide. |
| V2 | A / SC-002 | **Companion + webcam**: select the webcam on the TV after pairing | Live preview of the room; negotiated mode ≥ 720p30 reported by `Stats`. |
| V3 | A / SC-002 | **Companion + DSLR via HDMI-UVC** | Live preview; record camera model, adapter, mode and added latency. |
| V4 | B / SC-003 | Run the PXR conformance suite against the authoritative vectors and against live frames captured during V2 | 100% pixel equality; byte-identical repeat encodes. **Blocked until DEP-001 is supplied.** |
| V5 | C / SC-001 | Native NUI app on the TV showing the preview in mirrored and non-mirrored modes | Preview renders; remote keys per [ui-interaction.md](./contracts/ui-interaction.md) (incl. Play/Pause and OK-hold ≥ 250 ms) verified and recorded; SecureRepository availability for the pairing secret recorded. |
| V6 | D / SC-004 | Learner draws a line, a circle and "T" (two strokes); a parent waves a hand in view | Trail follows the fingertip; no line joins the two strokes of "T"; the parent's motion is not drawn. Capture-to-trail p95 < 150 ms measured via Ping/Pong clock sync + frame timestamps. |
| V7 | D | Cover the hand mid-stroke for ~1 s, then continue | Stroke suspends; no bridging line; resumes as a new segment. |
| V8 | E / SC-005 | English Free Writing: write A, a, B, b, O, 0 (in letter mode), l, I | Ranked candidates; correct accepted identities; ambiguous items return Uncertain rather than guesses. Results logged to the evaluation report (aggregates only). |
| V9 | E / US3-5 | Guided mode target "A"; the child writes "B" | Feedback is for **B** (or a retry prompt), never "A for Apple". |
| V10 | F / SC-006 | Hindi: write अ, क, कि (क + ि), क्ष (if in the inventory), ं on a consonant | Correct Unicode output and shaped rendering; matra composition recognized regardless of stroke order. |
| V11 | G / SC-007 | Number mode: write 5; 1 then 5; १५; 100; १००; 0; 105 | 5 → five objects; 15 (not two exercises); १५ → value 15, text preserved; 100 objects grouped; zero explanation; 105 → OutOfRange explanation, never clipped. |
| V12 | H / SC-009 | For each recognized result in V8–V11, observe speech and animation; press replay twice quickly; select a stroke demonstration; show 37 in place-value view | Audio matches identity/value; no overlapping speech; the counting animation's reported count = value; the demonstration is labelled and does not replace the child's drawing; place value shows 3 tens + 7 ones beside the numeral 37. |
| V13 | I / SC-011 | Unplug the internet uplink (LAN kept) and repeat V6, V8, V10, V11 | All core functions work. |
| V14 | I / SC-011 | Connect to the companion with no token, a wrong fingerprint and from a non-LAN address | All rejected; zero media bytes sent (packet capture). |
| V15 | I / SC-011 | After a full session, inspect TV app storage and companion disk | No frames, images, trajectories or audio recordings persisted; only settings + aggregate diagnostics. |
| V16 | I / SC-012 | 60-minute continuous Free Writing session with the diagnostics overlay | fps, latency percentiles, drops and memory trend recorded; after 10-min warm-up, growth ≤ 5 MB/hour (NFR-007 threshold, research.md R12). |
| V17 | I / US11 | Unplug the camera mid-stroke; kill the companion network mid-session; overload the companion CPU | Writing suspends, recovery is offered, no phantom lines, frames are dropped under load while the UI stays responsive. |
| V18 | SC-010 | Each of the six modes + the dwell and remote pen alternatives | All complete an exercise; the tracing outline stays distinct from the child's trace. |
| V19 | SC-014 / US10 | Activate an edited content package; load the isolated RTL and vertical test script packs in the test harness | The new association is used without code change; English/Hindi regression suite passes. |
| V20 | FR-026 / §4.4 | Tracking reliability matrix: ≥ 3 lighting levels × backlit, ≥ 3 skin-tone groups (consenting participants, DEP-008), cluttered vs plain background, child vs adult hand size, sleeve variations | Per-condition tracking-loss rate, fingertip jitter and false-pen-down rate reported in `docs/evaluation/tracking-reliability.md`; no condition is silently excluded. |

## 6. Recording results

- **Capability matrix** (`docs/capability-matrix.md`): TV model/firmware/Tizen/.NET, camera,
  capture path, and each verified capability with date, tester and evidence reference.
- **Recognition evaluation** (`docs/evaluation/`): per-symbol, per-script and per-category
  accuracy, false accept/reject and unknown rejection, with counts and denominators (§4.4). The
  report states whether its data was recorded or synthetic.
- **Benchmarks**: NFR-001–007 measured values with method and sample sizes (DEP-009).
- **Feasibility checkpoint** (`docs/feasibility-checkpoint.md`): Gates A–D results and the owner's
  sign-off to proceed past prototypes (§4.2).
- **Content review** (`docs/content-review.md`): educator and native-speaker sign-off per package
  version (§4.7).
- A failed gate gets an entry describing the investigation and the architectural review outcome
  (§4.2).
