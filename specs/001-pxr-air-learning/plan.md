# Implementation Plan: PXR Air Learning Engine — Initial Release

**Branch**: `001-pxr-air-learning` | **Date**: 2026-12-09 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-pxr-air-learning/spec.md`

**Note**: This template is filled in by the `/speckit-plan` command; its definition describes the execution workflow.

## Summary

A child air-writes letters and numbers with an index finger in front of a camera. A native
Tizen.NUI application on a Samsung TV shows the live view and the child's real trail, recognizes
the symbol from PXR pixel evidence plus stroke timing, and responds with validated speech and
animation. English, Hindi and numbers 0–100 are supported, offline and privacy-first.

**Technical approach** (from [research.md](./research.md)):

- **Shared core**: a modular monolith of platform-independent .NET libraries (`net6.0;net8.0`)
  covering PXR, writing reconstruction, recognition, script/language packs, education content and
  the session state machine. The same code runs on the TV, the companion and in unit tests.
- **Acquisition**: two providers behind one camera contract.
  - The *companion* path is the default: a LAN device captures UVC or HDMI-capture video, converts
    to PXR, tracks the hand, and streams preview frames plus fingertip observations to the TV
    over pinned TLS.
  - The *direct* path is attempted only if Samsung partner-level camera privileges are available
    (R2).
- **Tracking**: palm detector + 21-point landmark models behind `IInferenceRuntime` (Tizen ML
  SingleShot on TV, ONNX Runtime on companion), plus a project-owned deterministic temporal
  filter and pinch/dwell/remote pen control.
- **Recognition**: a hybrid of a stroke point-cloud matcher ($P family) and deterministic features
  from the rasterized **PXR character canvas**, with score fusion, explicit rejection and
  Devanagari structural rules in the Hindi pack.
- **Feedback**: prerecorded, educator-validated audio (primary); NUI vector/Lottie animation driven
  by JSON content packages; a single sequencer that prevents overlapping speech.
- **Gates first**: implementation starts with the physical feasibility spikes (Gates A–D) before
  building the full learning experience (constitution §4.2).

## Technical Context

**Language/Version**: C# (LangVersion 12) on .NET. Core libraries multi-target `net6.0;net8.0`.
The TV app targets `net8.0-tizen` on Tizen 10.0 TVs or `net6.0-tizen` on Tizen 9.0 TVs, matched to
the declared TV (R1). The companion uses `net8.0`.

**Primary Dependencies**:
- *TV*: TizenFX (Tizen.NUI, Tizen.NUI.BaseComponents.VectorGraphics, Tizen.Multimedia
  [Camera, Player/AudioPlayback], Tizen.MachineLearning.Inference, Tizen.Uix.Tts optional,
  Tizen.Applications.Preference).
- *Companion*: OpenCvSharp4 (UVC capture only), Microsoft.ML.OnnxRuntime (CPU), ASP.NET Core
  Kestrel (WebSocket/TLS).
- *Models*: MediaPipe-architecture palm detection + hand landmark (TFLite/ONNX), license recorded
  in the dependency register.
- *Tests*: xUnit, FsCheck, BenchmarkDotNet.
- Every dependency is evaluated per §3.1 in `docs/dependency-register.md` before adoption.

**Storage**: No database. Parent settings use Tizen.Applications.Preference (TV) or a JSON file
(companion). Content packages are read-only JSON + assets in the app package. **No child images,
frames, trajectories or audio are persisted by default** (Principle XIX).

**Testing**: xUnit unit + property tests (PXR, transforms, state machine, reconstruction,
recognition, numbers, content). Shared contract test suites for providers and language packs.
Recorded/synthetic trajectory fixtures, labelled as such. BenchmarkDotNet micro-benchmarks.
On-device scripted gate protocols ([quickstart.md](./quickstart.md)).

**Target Platform**: Samsung Smart TV (Tizen TV profile, 9.0 or 10.0, exact model pending
DEP-002), 1920×1080 UI resolution on a 65" panel. Companion on Linux or Windows x64/arm64 on the
same LAN.

**Project Type**: Native TV application + reusable libraries + LAN companion service (modular
monolith; the companion exists only because of R2's platform constraint).

**Performance Goals**: Capture ≥ 720p@30 FPS; trail render ≥ 30 FPS (60 preferred); tracking ≥ 20
updates/s; capture-to-trail latency p95 < 150 ms (75 preferred); recognition p95 < 500 ms after
completion; feedback onset < 1 s; 60 min sessions without memory growth (NFR-001–007).

**Constraints**: Offline core (LAN allowed); no cloud; no frame persistence; bounded queues with
frame dropping; no full-frame hex serialization; officially supported APIs only; TV
CPU/GPU/memory budgets unknown until Gate C; remote-control-only navigation for UI.

**Scale/Scope**: Single household, 1 active learner + bystanders per session. Inventory:
- 52 English letters;
- the educator-reviewed Hindi introductory inventory (~13 vowels + ~36 consonants + matras,
  selected conjuncts and signs; exact list per DEP-003);
- 101 numeric values × 2 scripts;
- 6 learning modes;
- ~10–12 TV screens.

**Pending inputs** (not design unknowns; each is isolated behind a contract and named in the
blocking gate):
1. PXR specification/codec (DEP-001 → Gate B).
2. TV model/firmware and camera hardware (DEP-002 → Gates A/C).
3. Samsung partner status for direct camera access (R2 → direct path of Gate A).
4. Educator-reviewed Hindi inventory (DEP-003 → Gate F).

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

| # | Principle / section | Plan compliance | Pre-research | Post-design |
|---|---------------------|-----------------|--------------|-------------|
| I | PXR-First (NN) | `Pxr.Core` runtime matrix used by frame processing and the character canvas; `Pxr.Codec` contract, implemented only from the authoritative spec (R9); raster recognizer consumes PXR canvas (R5). | PASS | PASS (codec impl blocked on DEP-001; nothing invented) |
| II | Real-world camera, hardware independence | `ICameraProvider` contract; UVC webcam + DSLR via HDMI-UVC; companion path; DSLR not assumed to be a webcam. | PASS | PASS |
| III | Tizen.NUI + .NET (NN) | TV UI is a Tizen.NUI app; the companion has no UI beyond pairing/status and does not replace the NUI experience; core = reusable .NET libraries; TFM matched to TV (R1). | PASS | PASS |
| IV | Platform capability verification | Gate A–D spikes first; capability matrix; no privilege bypass; companion authenticated. | PASS | PASS |
| V | Real-time video & feedback | Preview modes incl. mirror/non-mirror/canvas-only/split; frame-sequence-aligned trail; one shared `DisplayTransform` (R8). | PASS | PASS |
| VI | Hand & fingertip tracking | Landmark models + temporal filter; learner lock; no face ID; no skin-only method (R3). | PASS | PASS |
| VII | Virtual pen | Pinch / dwell / remote `IPenStateSource`s; state machine; no bridging across loss (R4). | PASS | PASS |
| VIII | Temporal reconstruction | Raw → filtered → strokes → PXR canvas → identity → glyph kept distinct ([data-model.md](./data-model.md)). | PASS | PASS |
| IX | Algorithmic recognition (NN) | Hybrid $P + PXR raster recognizer, ranked candidates, rejection; expected answer is never an input to the recognizer (R5). | PASS | PASS |
| X | Language independence | `IScriptPack`/`ILanguagePack` contracts; grapheme = Unicode sequence; direction metadata. | PASS | PASS |
| XI | English | `Languages.English` pack: 52 letters, names vs sounds, multi-example content. | PASS | PASS |
| XII | Hindi/Devanagari | `Languages.Hindi` pack with structural rules; educator inventory (DEP-003). | PASS | PASS (inventory pending) |
| XIII | Numbers 0–100 | Number assembler; value ≠ text; out-of-range explicit (R6). | PASS | PASS |
| XIV | Speech | Prerecorded validated audio primary; TTS optional; sequencer (R7). | PASS | PASS |
| XV | Animation | NUI animation engine independent of recognition; count = value. | PASS | PASS |
| XVI | Structured content | JSON packages + schema + validator (R11). | PASS | PASS |
| XVII | Child/parent experience | Parent settings screen; non-shaming copy reviewed; pause/stop always reachable from remote. | PASS | PASS |
| XVIII | Learning modes | All six modes share one session engine; guided target never fed to recognizer. | PASS | PASS |
| XIX | Child privacy (NN) | No persistence of frames/trajectories; pinned TLS; LAN-only; camera indicator; mic unused (R10). | PASS | PASS |
| XX | Performance | Bounded queues, pooled buffers, frame dropping, on-device diagnostics; targets measured at Gate I. | PASS | PASS |
| XXI | Modular architecture | 26 logical modules mapped to 13 projects; no cycles (enforced by an architecture test). | PASS | PASS |
| XXII | Offline-first | All models, audio, content bundled; companion LAN only. | PASS | PASS |
| XXIII | Accessibility | Dwell/remote alternatives, calibration, large text, reduced motion, no colour-only cues. | PASS | PASS |
| XXIV | Extensibility | Script/language/recognizer/provider plug-in contracts ([contracts/extension-interfaces.md](./contracts/extension-interfaces.md)). | PASS | PASS |
| §4.2 | Feasibility gates | Gates A–I are explicit phases; spikes before full build; simulated results never recorded as gate passes. | PASS | PASS |
| §4.3 | Testing | All 26 required test categories mapped to test projects (see Project Structure). | PASS | PASS |
| §4.5 | No substitutes | Mocks live only under `tests/` and `tools/`, clearly named `Fake*`/`Synthetic*`; production DI has no fake registrations (architecture test). | PASS | PASS |

**Result**: PASS. There are no unjustified violations. Two structural choices that add complexity
are justified in Complexity Tracking. Four pending inputs block specific gates, not the design.

## Project Structure

### Documentation (this feature)

```text
specs/001-pxr-air-learning/
├── plan.md              # This file (/speckit-plan command output)
├── research.md          # Phase 0 output (/speckit-plan command)
├── data-model.md        # Phase 1 output (/speckit-plan command)
├── quickstart.md        # Phase 1 output (/speckit-plan command)
├── contracts/           # Phase 1 output (/speckit-plan command)
│   ├── extension-interfaces.md     # Library plug-in contracts (camera, inference, recognizer, script/language, speech, animation)
│   ├── companion-protocol.md       # TV ↔ companion pairing + wire protocol
│   ├── content-package.schema.json # Educational content package schema
│   └── ui-interaction.md           # Screens, remote-key map, pen controls, accessibility rules
├── checklists/
│   └── requirements.md
└── tasks.md             # Phase 2 output (/speckit-tasks command - NOT created by /speckit-plan)
```

### Source Code (repository root)

```text
AirLearning.sln
Directory.Build.props                 # LangVersion, nullable, warnings-as-errors, shared TFMs

src/
├── Pxr.Core/                         # [M1] PxrMatrix, PixelFormat, PixelOrder, RegionView, pooled buffers
├── Pxr.Codec/                        # [M2] IPxrCodec contract + conformance harness; impl from authoritative spec (DEP-001)
├── AirLearning.Core/                 # Domain entities, coordinate systems & DisplayTransform, settings
│                                     #   (ISettingsStore, ISecretStore — required from US1),
│                                     #   [M22] Learning Session state (LearningSession, SessionResourceManager),
│                                     #   [M23] Parent Configuration, [M24] Privacy & Security, [M25] Diagnostics
├── AirLearning.Capture/              # [M3] ICameraProvider contract, frame pump (bounded queue, drop policy),
│                                     #   companion protocol client/server shared types
├── AirLearning.Vision/               # [M7] Frame processing, [M8] hand detection, [M9] fingertip tracking,
│                                     #   [M10] gesture/pen-state sources, IInferenceRuntime contract
├── AirLearning.Vision.Onnx/          # OnnxInferenceRuntime (net8.0 library; used by Companion, tests, tools)
├── AirLearning.Writing/              # [M11] Air-writing state machine, [M12] stroke reconstruction,
│                                     #   [M13] PXR character rasterization
├── AirLearning.Recognition/          # [M14] character recognition ($P + PXR raster + fusion),
│                                     #   [M15] number assembler, [M16] script & language framework contracts
├── AirLearning.Languages.English/    # [M17] English script/language pack (templates, rules)
├── AirLearning.Languages.Hindi/      # [M18] Devanagari script pack (structural rules, composition)
├── AirLearning.Education/            # [M19] knowledge engine (content loader/validator), feedback sequencer,
│                                     #   [M20] ISpeechProvider + [M21] IAnimationDirector contracts,
│                                     #   learning modes, and [M22] SessionOrchestrator: the single owner that
│                                     #   wires state machine → recognition coordinator → knowledge engine →
│                                     #   feedback for the active mode/language (platform-free, unit-testable)
├── AirLearning.Tizen/                # TV platform adapters: [M4] Tizen camera provider (direct path),
│                                     #   Tizen ML SingleShot runtime, audio/TTS providers, preferences
├── AirLearning.Tv/                   # [M26] Tizen.NUI presentation app (screens, trail canvas, animations),
│                                     #   composition root; tizen-manifest.xml (privileges)
└── AirLearning.Companion/            # [M5][M6] Companion service: UVC/HDMI-UVC capture (webcam & DSLR providers),
                                      #   PXR conversion, tracking (via Vision.Onnx), pairing, wss server

content/
├── en/                               # English package: package.json + audio/ + animations/
├── hi/                               # Hindi package
└── numbers/                          # Shared numeric package (both scripts)

models/                               # Hand models (.tflite/.onnx) + MODEL_CARDS.md (license, hash, source)

tools/
├── AirLearning.ContentValidator/     # CLI: validates content packages against the schema + rules
└── AirLearning.FixtureRecorder/      # DEV-ONLY: records labelled trajectory fixtures (consent required, DEP-008)

tests/
├── Pxr.Tests/                        # encoding/decoding, pixel equality, lossless compression, determinism
├── AirLearning.Core.Tests/           # coordinate transforms, mirroring, session, privacy/permission rules
├── AirLearning.Capture.Tests/        # camera-provider contract suite, disconnection, network interruption
├── AirLearning.Vision.Tests/         # fingertip tracking & gesture tests on fixtures; runtime conformance
├── AirLearning.Writing.Tests/        # state machine transitions, stroke reconstruction, multi-stroke, normalization
├── AirLearning.Recognition.Tests/    # English, Hindi, Devanagari composition, numeric recognition, segmentation, range
├── AirLearning.Education.Tests/      # content validation, pronunciation coverage, animation object-count
├── AirLearning.Architecture.Tests/   # dependency direction, no cycles, no Fake*/Synthetic* in production
├── AirLearning.TestKit/              # test-only shared Fake*/Synthetic* doubles and fixture loaders
├── AirLearning.Benchmarks/           # BenchmarkDotNet: PXR, rasterization, recognizers
├── fixtures/                         # trajectories/{recorded,synthetic}/..., frames/{synthetic}/..., pxr-vectors/
└── device/                           # scripted on-TV gate protocols + result templates

docs/
├── capability-matrix.md              # TV model/firmware/camera/path evidence (Principle IV)
├── dependency-register.md            # §3.1 evaluation of every third-party dependency & model
├── coordinate-systems.md             # documented transforms (§3.3)
├── feasibility-checkpoint.md         # Gates A–D outcome + owner decision to proceed (§4.2)
├── hindi-inventory.md                # educator-reviewed Devanagari inventory (DEP-003)
├── privacy-assessment.md             # FR-092 child-privacy, data-protection & distribution assessment
├── content-review.md                 # educator / native-speaker sign-off log (§4.7)
├── security-review.md, release-audit.md, extending-languages.md
└── evaluation/                       # recognition + tracking-reliability evaluation reports (§4.4)

scripts/build.ps1                     # build + test + content validation in one command
```

**Structure Decision**: A single solution, organized as a modular monolith. The 26 constitutional
logical modules ([M1]–[M26], as numbered in Principle XXI) map onto 14 source projects grouped by
dependency stability, not one project per module.

Dependencies point inward:
- `Tv`, `Tizen` and `Companion` depend on the domain libraries.
- The domain libraries depend on nothing platform-specific.

`AirLearning.Architecture.Tests` enforces this. The companion is a separate process only because
of the R2 platform constraint (§3.1, Principle XXI "unless separate deployment is technically
necessary").

### Implementation phasing (input to `/speckit-tasks`)

| Phase | Content | Exit criterion |
|-------|---------|----------------|
| 0 — Foundations | Solution, Directory.Build.props, architecture tests, `Pxr.Core`, coordinate transforms, docs skeletons | Unit tests green on dev machine |
| 1 — Feasibility spikes | Gate A (companion capture webcam + HDMI-UVC DSLR; direct-path probe), Gate C (NUI app on TV + preview), Gate B harness (runs once spec arrives), Gate D (tracking + trail, latency) | **Feasibility checkpoint** (`docs/feasibility-checkpoint.md`): Gates A, C and D passed on physical hardware, and Gate B passed or covered by an owner-approved deviation while DEP-001 is pending. No phase ≥ 2 work proceeds beyond prototypes until it is signed off; failures trigger architectural review (§4.2) |
| 2 — Writing & recognition core | State machine, reconstruction, rasterization, $P + raster recognizers, English pack, numbers | Gates E, G on recorded data |
| 3 — Hindi | Devanagari pack, composition rules, educator inventory | Gate F |
| 4 — Education & feedback | Content packages, validator, audio, animations, sequencer | Gate H |
| 5 — Modes, parent controls, accessibility | Six modes, settings, calibration, alternatives | SC-010 |
| 6 — Hardening | Privacy/security tests, offline tests, 60-min soak, overload, recovery | Gate I; release audit (SC-015) |

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

These choices are not constitutional violations, but they add complexity and are recorded for
review.

| Choice | Why Needed | Simpler Alternative Rejected Because |
|--------|------------|-------------------------------------|
| Separate companion process/device | Third-party camera access on Samsung TV reportedly needs partner-level privileges (R2); Principle IV forbids bypass | Direct-only path would block the whole product on an unconfirmed business prerequisite |
| Two inference runtimes (Tizen ML on TV, ONNX Runtime on companion) | Tracking must run where frames are acquired; neither runtime exists on both sides | A single runtime is unavailable on Tizen (ONNX Runtime) or immature in .NET off-device (TFLite bindings); a cross-runtime conformance test limits divergence |
| Dual TFM (`net6.0;net8.0`) for core libraries | TV generation (Tizen 9 vs 10) not yet declared (DEP-002) | Picking one TFM now risks shipping libraries the target TV cannot load; drop the unused TFM once the TV is declared |
