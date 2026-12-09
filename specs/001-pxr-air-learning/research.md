# Phase 0 Research: PXR Air Learning Engine — Initial Release

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md) | **Date**: 2026-12-09

Each item resolves a Technical Context unknown with **Decision / Rationale / Alternatives**.
Desk research cannot settle facts that need the physical TV, so each item lists the
**on-hardware verification** it needs. Those verifications are tasks under Feasibility Gates A–I
(constitution Principle IV). No item here claims a hardware result.

Items marked **PENDING INPUT** depend on information only the project owner can supply. They are
designed around (isolated behind a contract) so they don't block planning, but they do block
the named gate.

---

## R1 — .NET / Tizen runtime target

**Decision**: Build the TV application against **TizenFX with the .NET version matched to the
declared TV's Tizen generation**: `net8.0-tizen` for Tizen 10.0 TVs, `net6.0-tizen` for Tizen 9.0
TVs. All platform-independent libraries **multi-target `net6.0;net8.0`** so they run on either TV
generation and on the companion/dev machine without modification.

**Rationale**: Samsung's TV Extension release history pairs Tizen 9.0 with .NET 6 / TizenFX TV API
11.0.0, and Tizen 10.0 with .NET 8 / TizenFX TV API 12.x. The user's TV model and firmware are not
yet declared (DEP-002). Multi-targeting the core costs little and satisfies Principle III ("MUST
NOT select a .NET version merely because it is newer without confirming availability").

**Alternatives considered**:
- *Target .NET 10/11 (installed on the dev machine)*: rejected; no evidence Samsung TVs ship
  these runtimes.
- *netstandard2.0 only*: rejected; it loses `Span<T>`/`ArrayPool` performance APIs and modern
  language features needed for allocation-free PXR processing (Principle XX).

**On-hardware verification**: Gate C. Read the TV's Tizen version from Settings / `sdb capability`,
then install and launch a minimal NUI app built for the matching TFM.

**Implementation amendment (2026-12-09, verified during T002/T007 on the dev machine)**:
- The `net8.0-tizen` workload is not installed, and the dev machine has only .NET SDK 10/11.
  The TV projects instead use the **`Tizen.NET.Sdk/1.2.1` MSBuild SDK from NuGet**, with a
  `tizenNN` target framework. A test NUI app built and packaged into a signed `.tpk` with this setup.
- A `tizenNN` app **cannot reference `net6.0`/`net8.0` libraries** (NuGet error NU1201, reproduced).
  The domain libraries therefore multi-target **`netstandard2.1;net8.0`**: `netstandard2.1` is
  consumed by the TV app and keeps `Span<T>`/`ArrayPool`, and `net8.0` is used by tests, the
  companion and tools. C# 12 is used everywhere, with an `IsExternalInit` polyfill for records.
- The default TV TFM is **`tizen80`**, which means TizenFX **API level 8 = Tizen platform 6.5** (2022 TVs).
  (Correction, 2026-12-09: this was earlier mislabelled "Tizen 8.0".) An API-8 app runs on Tizen 6.5 and every
  newer platform, so it covers the widest range of current TVs, including the owner's 2023 Q60C (Tizen 7.0).
  The manifest `api-version` is the *platform* version and is therefore `6.5`; a value of `8` would make
  Tizen 6.5–7.0 TVs refuse installation. Mapping: tizen90 = API9 = Tizen 7.0; tizen10.0 = API10 = Tizen 8.0.

**Sources**: [TV Extension release history](https://developer.samsung.com/smarttv/develop/tools/tv-extension/release-history.html),
[Tizen .NET TV](https://developer.samsung.com/tv/tizen-net-tv),
[TizenFX API docs](https://docs.tizen.org/application/dotnet/api/TizenFX).

---

## R2 — Camera acquisition path on Samsung TV (highest-risk item)

**Decision**: Implement **two acquisition paths behind one `ICameraProvider` contract**:

1. **Companion path (default for development and the likely release path)**: a local companion
   device (mini PC / single-board computer running .NET 8) acquires frames from a UVC webcam or a
   DSLR via an HDMI-to-USB UVC capture adapter. It converts decoded pixels to PXR, runs hand
   tracking, and sends the TV an authenticated, encrypted stream of preview frames plus fingertip
   observations ([contracts/companion-protocol.md](./contracts/companion-protocol.md)).
2. **Direct TV path (preferred by Principle II, conditional)**: `Tizen.Multimedia.Camera` on the
   TV, used only if the TV exposes the USB camera **and** the project holds the required
   privileges.

The core learning engine is identical on both paths (Principle II).

**Rationale**: The only source found says camera use on Tizen TV needs the Samsung developer
camera privilege (`http://developer.samsung.com/privilege/camera`) **and a partner-level
certificate**. That source is the `flutter_webrtc_tizen` README, which is not official. Recent
TizenFX work (Tizen 11 TV build, a `UsbCameraApp` sample, privacy-shutter camera APIs) shows USB
camera support exists on TV but does not document third-party access. Principle IV forbids
privilege bypass, so a partner certificate is a business prerequisite, not something the
engineering team can work around. The companion path is fully under project control and still
satisfies Principles II, IV and XIX when authenticated and LAN-local.

**DSLR**: Use an **HDMI-to-USB UVC capture adapter** (camera clean-HDMI live view → UVC). The
DSLR then appears as a standard UVC device to either path. Capture-card latency must be measured
(NFR-004). Manufacturer SDK live-view remains an alternative provider but is not planned for the
first release.

**Alternatives considered**:
- *Direct path only*: rejected; it blocks the whole product on an unconfirmed partner certificate.
- *Companion streams video into the TV's media player (RTSP/HLS)*: rejected as the primary design.
  Player buffering typically adds hundreds of ms, which breaks the trail-to-video alignment
  requirement (FR-020/021). It is kept as a fallback for preview only.
- *WebRTC*: viable, but too complex a dependency surface for Tizen .NET; revisit if the MJPEG
  preview fails its benchmark.

**PENDING INPUT**: Does the project owner hold, or intend to apply for, Samsung partner status?
This decides whether the direct path is attempted in Gate A.

**On-hardware verification**: Gate A/C spike: (a) enumerate cameras on the TV with the public
`camera` privilege and record the error; (b) companion → TV preview at 720p30 with measured
glass-to-glass latency.

**Sources**: [flutter_webrtc_tizen (TV camera privilege note)](https://pub.dev/packages/flutter_webrtc_tizen),
[TizenFX PR #7898 (Tizen 11 TV camera APIs)](https://github.com/Samsung/TizenFX/pull/7898),
[Tizen privilege reference](https://github.com/Samsung/tizen-docs/blob/master/docs/application/web/tutorials/sec-privileges.md).

---

## R3 — Hand detection and index-fingertip tracking

**Decision**: Use a **two-stage neural pipeline**: palm/hand detector → 21-point hand-landmark
regressor (MediaPipe Hands architecture), with index-fingertip = landmark 8. Add a
**deterministic temporal layer** owned by the project: ROI tracking between frames,
One-Euro-style jitter filtering, confidence gating and occlusion detection. Models run behind an
`IInferenceRuntime` contract:

- **TV**: `Tizen.MachineLearning.Inference.SingleShot` with TensorFlow Lite models.
- **Companion / dev / tests**: ONNX Runtime (CPU) with ONNX conversions of the same models.

A conformance test asserts both runtimes produce landmarks within tolerance on recorded fixtures.

**Rationale**: Principle VI requires landmark-based or equivalent geometric tracking that does not
rely only on skin colour and is robust across skin tones and lighting. MediaPipe Hands does
21-landmark regression on-device in real time, and quantized TFLite variants exist. Tizen .NET
loads arbitrary TFLite models through `SingleShot`. No vendor service is required (Principle VI).
The models are files, so they can be replaced.

**Alternatives considered**:
- *Pure classical CV (skin segmentation + convex hull)*: rejected as the sole method by
  Principle VI; kept only as an optional ROI hint.
- *Tizen MediaVision hand pose*: availability on the TV profile is unverified; may be evaluated
  in the Gate D spike.
- *Cloud hand tracking*: prohibited by Principles XIX and XXII.

**Licensing**: Model weights must be recorded in the dependency register with their license
(MediaPipe models are published under Apache-2.0; verify per model card before bundling).

**On-hardware verification**: Gate D. Tracking ≥ 20 updates/s (NFR-003) on the node that runs
tracking.

**Sources**: [Tizen ML Inference guide](https://docs.tizen.org/application/dotnet/guides/machine-learning/machine-learning-inference),
[SingleShot guide](https://docs.tizen.org/application/dotnet/guides/machine-learning/singleshot),
[MediaPipe Hands paper](https://arxiv.org/pdf/2006.10214),
[Quantized hand landmarks model](https://huggingface.co/STMicroelectronics/hand_landmarks).

---

## R4 — Virtual pen (pen-down / pen-up) and alternative controls

**Decision**: Configurable `IPenStateSource` implementations, combined by the air-writing state
machine:

| Mechanism | Default | Purpose |
|-----------|---------|---------|
| **Pinch** (thumb-tip ↔ index-tip distance normalized by hand scale, with hysteresis) | Default writing gesture | Hands-free pen-down. |
| **Writing-area dwell** (fingertip inside calibrated region, still for *t* ms → pen-down) | Alternative | Children who cannot pinch (Principle VII, XXIII). |
| **Remote control hold** (hold OK / Enter = pen-down) | Alternative / parent-assisted | Parent-assisted mode; accessibility fallback. |

Character completion uses a **configurable idle timeout** after the last pen-up, defaulting to
1200 ms for characters and 1500 ms between digits. Parents can also press the remote's
**Play/Pause** key ("done").

In Remote pen mode, **OK held ≥ 250 ms** is pen-down. Shorter OK presses never create strokes,
which avoids confusing a tap with a tiny stroke. In the other pen modes, a tap on OK also means
"done". If a remote model lacks Play/Pause (verified at Gate C), the on-screen Done button is used
instead.

**Rationale**: Air writing has no physical pen-up. Pinch is reliable with landmark models and
avoids false strokes. Timeouts need physical tuning (DEP-006), so they are settings, not
constants.

**Alternatives considered**: open-palm vs index-only pose classification (kept as a future
`IPenStateSource`); depth-based "push" (not available from a monocular camera, §3.3).

---

## R5 — Character recognition approach

**Decision**: A **hybrid, deterministic-first recognizer** behind `IRecognizer`, with fused
scores and explicit rejection:

1. **Stroke-geometry recognizer**: a point-cloud matcher (the **$P recognizer** family), which is
   naturally invariant to stroke order and direction and handles multi-stroke symbols. It runs on
   resampled, normalized reconstructed strokes.
2. **PXR raster recognizer**: the reconstructed strokes are rasterized into a binary **PXR
   character canvas** (e.g. 64×64 after aspect-preserving normalization). Deterministic features
   are extracted from it: zoning density, directional (chain-code) histograms, connected
   components, holes/closed contours, skeleton endpoints/junctions. Classification is k-NN
   against templates.
3. **Score fusion + rejection**: a weighted combination produces a ranked candidate list.
   Calibrated thresholds give `Accepted`, `Uncertain` or `Unknown` (FR-042/044).
4. **Script plugins** add structural rules. For Devanagari these are: shirorekha (headline)
   detection, matra placement relative to the consonant body, and component-composition grammar
   yielding the correct Unicode sequence.

An optional small CNN on PXR canvases may be added later through the same interface, only after
authorized data collection (DEP-008).

**Rationale**:
- Principle IX requires recognition from actual PXR pixels plus temporal evidence, deterministic
  where practical, and replaceable algorithms. Using both modalities makes PXR evidence
  load-bearing rather than decorative (FR-006).
- $P-style matching needs few templates per class, which suits the first release: there is no
  large child air-writing dataset yet, and Principle XIX restricts collecting one.

**Alternatives considered**:
- *CNN-only classifier*: needs a large labeled dataset and makes rejection harder to calibrate;
  deferred.
- *Lesson-conditioned matching*: prohibited by Principle IX and §4.5.

---

## R6 — Number recognition and segmentation

**Decision**: Digits are recognized individually by the same hybrid recognizer, using
script-specific digit template sets (Western Arabic, Devanagari). A **number assembler**:

- groups completed digit clusters left-to-right by horizontal gaps between stroke bounding boxes;
- keeps the number "open" until the number-completion timeout or the remote Play/Pause "done" key;
- maps digit identities to a numeric value.

The textual numeral (e.g. "१५") is stored separately from the value (15). Values outside 0–100
produce `OutOfRange` and are never clipped (FR-064).

**Mixed scripts and leading zeros (DEP-010), initial policy**:
- A number whose digits come from mixed scripts is `Uncertain`, and the child is asked to retry.
- A leading zero ("05") is accepted as written, its value is 5, and the feedback shows "5".

The educator review may change this policy, since it lives in configuration.

---

## R7 — Speech

**Decision**: **Validated prerecorded audio is the primary provider** for all English and Hindi
educational phrases, letter names, sounds and number names. `Tizen.Uix.Tts` is a secondary
`ISpeechProvider`, used only for a language whose TV voice is confirmed and reviewed.
Playback goes through a single **feedback sequencer** that queues and cancels utterances, so
responses never overlap (FR-066).

**Rationale**: `Tizen.Uix.Tts` exists and can request specific voices, but no source confirms a
Hindi voice in the TV engine. Community reports also describe Samsung's Hindi TTS voice as
limited. Principle XIV requires offline-capable, educator-validated pronunciation; recorded audio
validated by native speakers meets that requirement and is deterministic.

**Alternatives considered**: bundled third-party offline TTS engine (licensing/size/Tizen
compatibility unverified, so deferred); cloud TTS (violates offline-first for core use).

**On-hardware verification**: Gate H. Enumerate `TtsClient` supported voices on the TV and record
them in the capability matrix.

**Sources**: [Tizen TTS guide](https://docs.tizen.org/application/dotnet/guides/uix/tts),
[Samsung TV TTS guide](https://developer.samsung.com/tv/develop/guides/fundamentals/text-to-speech),
[Samsung community: Hindi TTS voice issue](https://r2.community.samsung.com/t5/Tech-Talk/Samsung-TTS-Hindi-Language-Voice-issue/td-p/18489231).

---

## R8 — Live writing trail and video preview rendering in NUI

**Decision**:
- **Trail**: NUI `CanvasView` with one vector `Shape` per stroke, appending path points
  (`AddMoveTo` at stroke start, `AddLineTo` per accepted point). Strokes are separate shapes, so a
  pen-up can never be bridged (FR-032).
- **Fallback trail**: an incrementally rasterized RGBA overlay buffer (reusing the PXR rasterizer)
  displayed in an `ImageView`. Chosen if CanvasView misses the 30 FPS target (NFR-002).
- **Preview (companion path)**: per-frame JPEG preview (MJPEG over the secure channel), decoded by
  NUI's image pipeline. Each preview frame carries the frame sequence number its fingertip
  observations refer to, so the trail is drawn in the same coordinate frame (FR-021).
- **Preview (direct path)**: camera display bound to the NUI window/overlay surface.

**Rationale**: VectorGraphics `CanvasView`/`Shape` is documented for Tizen 6.5+ with path
commands, stroke width, caps and joins, which is everything a smooth crayon-like trail needs.
Real-time append performance is undocumented, so a benchmark task and a fallback are planned.

**Sources**: [NUI Vector Graphics overview](https://docs.tizen.org/application/dotnet/guides/user-interface/nui/vectorgraphics/Overview),
[Shape and Stroke](https://docs.tizen.org/application/dotnet/guides/user-interface/nui/vectorgraphics/ShapeAndStroke).


**Implementation amendment (T058, 2026-12-09)**: the Tizen.NET API 8 reference assemblies used for
`tizen80` expose neither `VectorGraphics.CanvasView` nor an in-memory image-buffer URL for
`ImageView`. Consequences:
- **Preview (companion path)**: JPEG previews are decoded in memory with
  `Tizen.Multimedia.Util.JpegDecoder` (RGBA8888) and drawn by `RgbaSurfaceView`, a NUI `Renderer`
  textured quad updated with `Texture.Upload(PixelData)`. Nothing is written to storage.
- **Trail**: on API 8 the **raster overlay is the primary renderer** (the same `RgbaSurfaceView`
  with blending). `CanvasView` is used only when building for a TFM whose API exposes it.
  `ParentConfiguration.TrailRenderer` keeps both options.
---

## R9 — PXR integration (DEP-001) — PENDING INPUT

**Decision**: Separate the **runtime PXR matrix** from the **PXR codec**:

- `Pxr.Core`: the in-memory binary `PxrMatrix` (width, height, colour format, pixel ordering,
  pooled byte buffer, region views). It is project-owned runtime representation, allocation-free
  in the hot path, never hex strings (Principle I, XX).
- `Pxr.Codec`: `IPxrCodec`, implemented **only** from the authoritative existing PXR
  specification once it is supplied. Until then, the codec project contains only the contract and
  the conformance-test harness (round-trip equality, determinism, lossless compression vectors).
  No PXR syntax is invented (DEP-001).

**Rationale**: Recognition and tracking work on runtime matrices; encoding is needed for
persistence/transport, conformance and Gate B. This split lets every other module proceed while
the specification is obtained, without silently redefining PXR (Principle I, FR-007).

**PENDING INPUT**: The PXR specification document or reference codec, its version and test
vectors. **Blocks Gate B.**

---

## R10 — Companion security (Principle XIX)

**Decision**:
- **Pairing: numeric comparison with commit-then-reveal**, the model used by Bluetooth Secure
  Simple Pairing's numeric comparison. It is bound to the companion's TLS certificate:
  1. The TV opens TLS to the companion and records the certificate fingerprint it sees,
     `fpSeen`.
  2. The TV sends a commitment `C = SHA-256("commit" ‖ nTV)` over a fresh 32-byte nonce `nTV`.
  3. The companion replies with its own nonce `nC`, and only then does the TV reveal `nTV`. The
     companion checks `C`.
  4. Each side computes `SAS = SHA-256("sas" ‖ fp ‖ nTV ‖ nC) mod 10^6`. The TV uses `fpSeen`;
     the companion uses its own fingerprint. Both display the 6-digit SAS.
  5. The parent confirms on **both** devices that the numbers match. Only then does the companion
     issue a 32-byte pairing secret over the already-verified channel, and the TV pins `fpSeen`.
- **Transport**: WebSocket over TLS (`wss`) on the LAN. There is no unauthenticated endpoint: the
  companion rejects the upgrade before any frame is sent unless a valid session token derived
  from the pairing secret is presented.
- **Secret storage**: on the TV, the pairing secret goes in `Tizen.Security.SecureRepository`
  (DataManager) if the TV profile exposes it. Gate C verifies this and records it in the
  capability matrix. The fallback is the app's private data directory, which only the app's
  sandbox can read. On the companion, secrets and the TLS key live in the config directory and
  are readable only by the service account. Settings (`ParentConfiguration`) never contain the
  secret.
- **Data**: frames are held in memory only; neither side writes them to disk. The companion
  refuses non-LAN source addresses by default.

**Rationale**: FR-091 requires authenticated, secured local communication with no insecure
fallback.
- An HMAC keyed by a 6-digit code is **not** sufficient against an active LAN attacker: one
  observed response lets them brute-force the code offline (10^6 guesses) and then impersonate
  either side.
- With commit-then-reveal numeric comparison, a man-in-the-middle presents its own certificate,
  so the TV's SAS (computed from the attacker's fingerprint) differs from the companion's SAS.
  The commitment stops the attacker from grinding nonces to force a match, so its success chance
  is about 10⁻⁶ per pairing attempt. The parent's visual comparison closes the loop.
- The scheme needs only SHA-256, which the .NET base library provides, so no custom cryptographic
  primitive is implemented.

**Alternatives considered**:
- *HMAC challenge-response over a typed code*: rejected (offline brute force, above).
- *PAKE (CPace/SPAKE2)*: cryptographically sound with a typed code, but I identified no vetted
  .NET implementation suitable for Tizen. Implementing one in-house is riskier than numeric
  comparison.
- *Plain HTTP on LAN*: prohibited.
- *Mutual TLS with a project CA*: more operational burden for families; possible later.


**Implementation outcome (T050)**: `TizenSecretStore` probes SecureRepository at start-up with a
save, read and remove of a probe alias. If the probe works, `DataManager` is used (backend
`secure-repository`). Otherwise `EncryptedFileSecretStore` is used: AES-256-CBC with HMAC-SHA256,
and a 64-byte key in the app-private data directory (backend `app-private-encrypted`). The chosen
backend is reported to diagnostics, and the per-TV result is recorded at Gate C step 8.
---

## R11 — Educational content packaging

**Decision**: **Versioned JSON content packages** (one per language, plus a shared numbers
package) validated against a JSON Schema
([contracts/content-package.schema.json](./contracts/content-package.schema.json)). Assets
(audio, images, Lottie/vector animations) are referenced by relative path and hash. A
`ContentValidator` tool and an on-load validator both enforce the rules, so an invalid package
is never activated (FR-075).

**Rationale**: Principle XVI: data, not code; educators edit content without touching
recognition. Hashes and licensing fields make §4.7 asset provenance auditable.

---

## R12 — Testing and measurement toolchain

**Decision**:
- **Core libraries**: xUnit on the dev machine (`net8.0`), with property-based tests (FsCheck) for
  PXR round-trip/determinism and coordinate transforms.
- **Recognition**: deterministic tests on **recorded** and **synthetic** trajectory fixtures. Every
  fixture is labelled as recorded or synthetic in its metadata (§4.5).
- **Contract tests**: each `ICameraProvider`, `IInferenceRuntime`, `ISpeechProvider` and language
  pack passes a shared contract test suite.
- **Benchmarks**: BenchmarkDotNet on the dev machine for hot paths. On-device timing comes from
  the Diagnostics module (latency histograms, frame-drop counters, memory trend) and is exported
  as privacy-safe aggregate numbers only.
- **Device tests**: scripted manual protocols in [quickstart.md](./quickstart.md) per Gate, with
  results recorded in `docs/capability-matrix.md`.
- **Memory-growth acceptance (initial threshold for NFR-007, revisable under DEP-009)**: after a
  10-minute warm-up, steady-state growth of managed heap + process RSS must be **≤ 5 MB per
  hour**, and the fitted linear trend over the remaining 50 minutes must have a 95% confidence
  interval that includes zero growth or stays below that rate. Queue occupancy must stay below
  its configured bound throughout.

**Rationale**: §4.3 requires automated tests for critical computation. Physical gates need human
and on-device evidence, and synthetic data must never be the sole accuracy evidence (§4.4).

---

## Resolution summary

| Technical Context unknown | Resolution | Status |
|---------------------------|------------|--------|
| .NET / Tizen version | R1: multi-target core; TV TFM follows declared model | Resolved by design; verify at Gate C |
| Camera access on TV | R2: companion default + conditional direct path | Resolved by design; partner status is PENDING INPUT |
| Hand tracking | R3 | Resolved; verify at Gate D |
| Pen-up/down | R4 | Resolved; thresholds tuned at Gate D |
| Recognition | R5, R6 | Resolved; accuracy measured at Gates E–G |
| Speech | R7 | Resolved; voice enumeration at Gate H |
| Rendering | R8 | Resolved; benchmark-gated fallback |
| PXR codec | R9 | Contract resolved; **spec is PENDING INPUT (blocks Gate B)** |
| Companion security | R10 | Resolved |
| Content format | R11 | Resolved |
| Testing | R12 | Resolved |
| Reference hardware (DEP-002) | Design is model-agnostic (R1, R2) | **PENDING INPUT (blocks Gates A/C)** |
