---

description: "Task list for PXR Air Learning Engine — Initial Release"
---

# Tasks: PXR Air Learning Engine — Initial Release

**Input**: Design documents from `/specs/001-pxr-air-learning/`

**Prerequisites**: plan.md, spec.md, research.md, data-model.md, contracts/, quickstart.md

**Tests**: REQUIRED. Constitution §4.3 makes automated tests mandatory for critical computational
components, and spec §Required Testing Matrix lists the categories. Test tasks come first in each
story and MUST fail before implementation.

**Organization**: Tasks are grouped by user story so each story can be implemented and tested
independently. Device-protocol tasks (`tests/device/*.md`) are physical feasibility-gate
evidence. A result from a mock, emulator or synthetic fixture MUST NOT be recorded as a gate pass
(§4.5).

**Blocked tasks**: Tasks marked **BLOCKED(DEP-xxx)** cannot be completed until the named pending
input (plan.md → Technical Context → Pending inputs) is supplied. Everything else proceeds.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (e.g., US1, US2, US3)
- Include exact file paths in descriptions

## Path Conventions

The layout follows plan.md → Project Structure: `src/<Project>/`, `tests/<Project>.Tests/`,
`tools/`, `content/`, `models/`, `docs/` at the repository root. `<tv-tfm>` means `net8.0-tizen`
on a Tizen 10 TV or `net6.0-tizen` on a Tizen 9 TV (research.md R1).

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Project initialization and basic structure

- [X] T001 Create `AirLearning.sln` at the repo root and the folders `src/`, `tests/`, `tests/fixtures/`, `tests/device/`, `tools/`, `content/en/`, `content/hi/`, `content/numbers/`, `models/`, `docs/evaluation/` as listed in plan.md → Project Structure
- [X] T002 Create `Directory.Build.props` at the repo root setting `LangVersion=12`, `Nullable=enable`, `ImplicitUsings=enable`, `TreatWarningsAsErrors=true`, and a property `CoreTargetFrameworks=net6.0;net8.0` that the core libraries use for `TargetFrameworks`
- [X] T003 [P] Create `.editorconfig` at the repo root with C# conventions (file-scoped namespaces, `var` usage, naming rules: interfaces `I*`, test doubles must be named `Fake*` or `Synthetic*`)
- [X] T004 [P] Create `Directory.Packages.props` (central package management) pinning versions for xunit, xunit.runner.visualstudio, Microsoft.NET.Test.Sdk, FsCheck.Xunit, NetArchTest.Rules, BenchmarkDotNet, Microsoft.ML.OnnxRuntime, OpenCvSharp4 (+ runtime package for the companion OS), JsonSchema.Net
- [X] T005 Create class library projects targeting `$(CoreTargetFrameworks)`: `src/Pxr.Core`, `src/Pxr.Codec`, `src/AirLearning.Core`, `src/AirLearning.Capture`, `src/AirLearning.Vision`, `src/AirLearning.Writing`, `src/AirLearning.Recognition`, `src/AirLearning.Languages.English`, `src/AirLearning.Languages.Hindi`, `src/AirLearning.Education`, plus `src/AirLearning.Vision.Onnx` (net8.0 only, references Vision; holds the ONNX Runtime adapter); add project references so the dependency direction matches plan.md (Pxr.Core ← Pxr.Codec; Pxr.Core ← Core ← Capture ← Vision; Core ← Writing ← Recognition ← Languages.*; Recognition ← Education); add all to `AirLearning.sln`
- [X] T006 Create `src/AirLearning.Companion` as a `net8.0` ASP.NET Core (Kestrel) worker project referencing Pxr.Core, AirLearning.Core, AirLearning.Capture, AirLearning.Vision and AirLearning.Vision.Onnx; add to the solution
- [X] T007 Install the Tizen .NET workload / TV Extension matching the declared TV (research.md R1), then create `src/AirLearning.Tv` (Tizen.NUI application, `<tv-tfm>`) and `src/AirLearning.Tizen` (Tizen class library, `<tv-tfm>`) referencing all domain libraries; record SDK, workload and TizenFX versions in `docs/capability-matrix.md`. Partly BLOCKED(DEP-002): the TFM choice needs the TV's Tizen version; use `net8.0-tizen` provisionally
- [X] T008 Create xUnit test projects (`net8.0`) and add them to the solution: `tests/Pxr.Tests`, `tests/AirLearning.Core.Tests`, `tests/AirLearning.Capture.Tests`, `tests/AirLearning.Vision.Tests`, `tests/AirLearning.Writing.Tests`, `tests/AirLearning.Recognition.Tests`, `tests/AirLearning.Education.Tests`, `tests/AirLearning.Architecture.Tests`; plus the class library `tests/AirLearning.TestKit` (shared fakes and fixture loaders, referenced only by test projects) and the console project `tests/AirLearning.Benchmarks` (BenchmarkDotNet)
- [X] T009 [P] Create the console projects `tools/AirLearning.ContentValidator` (net8.0, references AirLearning.Education) and `tools/AirLearning.FixtureRecorder` (net8.0, references AirLearning.Capture and AirLearning.Vision.Onnx — never the Companion executable), and add them to the solution
- [X] T010 [P] Create the documentation skeletons `docs/capability-matrix.md` (table columns: TV model, firmware, Tizen, .NET, camera, capture path, capability, status Verified/Failed/Untested, date, tester, evidence), `docs/dependency-register.md` (columns per constitution §3.1), `docs/coordinate-systems.md`, `docs/feasibility-checkpoint.md` (Gates A–D outcome table + owner sign-off block), `docs/content-review.md` (sign-off log per package version) and `docs/evaluation/README.md`
- [X] T011 [P] Create `models/MODEL_CARDS.md` with a template entry: model name, source URL, license, sha256 (tflite + onnx), input/output tensor specs, conversion steps
- [X] T012 [P] Extend `.gitignore` with `bin/`, `obj/`, `*.tpk`, `BenchmarkDotNet.Artifacts/`, Tizen certificate profiles (`*.p12`, `profiles.xml`) and `tests/fixtures/recorded/private/`
- [X] T013 [P] Create `scripts/build.ps1` that runs `dotnet build AirLearning.sln -c Release`, `dotnet test AirLearning.sln -c Release`, then the content validator on `content/en content/hi content/numbers`, and exits non-zero on any failure

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Core infrastructure that MUST be complete before ANY user story can be implemented

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

### Tests for Foundational (write first, must fail)

- [X] T014 [P] Write PxrMatrix tests (construction validation, stride ≥ width×bpp, immutable source, derived matrices carry provenance and never alias the source buffer, pooled buffer returned on Dispose, Span access bounds) in `tests/Pxr.Tests/PxrMatrixTests.cs`
- [X] T015 [P] Write PixelRegion tests (bounds must lie inside the parent, view does not copy, optional Binary1 mask must match bounds size) in `tests/Pxr.Tests/PixelRegionTests.cs`
- [X] T016 [P] Write FsCheck property tests for coordinate transforms: DecodedFrame→NormalizedTracking→WritingCanvas→NuiDisplay round-trips within ε, mirroring the display does not change WritingCanvas coordinates, crop/letterbox mapping is consistent for video and trail (data-model.md §8) in `tests/AirLearning.Core.Tests/CoordinateTransformPropertyTests.cs`
- [X] T017 [P] Write architecture tests with NetArchTest: domain projects (Pxr.*, Core, Capture, Vision, Writing, Recognition, Languages.*, Education) have no reference to Tizen.* or OpenCvSharp; no circular project references; no type named `Fake*`/`Synthetic*` exists in any `src/` assembly, in `tests/AirLearning.Architecture.Tests/DependencyRulesTests.cs`

### Implementation for Foundational

- [X] T018 [P] Implement the `PixelFormat` (Rgb24, Rgba32, Gray8, Binary1) and `PixelOrder` (RowMajorTopLeft) enums with bytes-per-pixel helpers in `src/Pxr.Core/PixelFormat.cs`
- [X] T019 Implement `PxrMatrix` (width, height, format, order, stride, `ArrayPool<byte>`-rented buffer, `Span<byte>` row access, `pxrSpecVersion`, `Provenance` record of source + TransformDescriptor, IDisposable) in `src/Pxr.Core/PxrMatrix.cs` so that T014 passes
- [X] T020 Implement `PixelRegion` (non-copying view with optional mask, `Materialize()` creating a derived PxrMatrix) in `src/Pxr.Core/PixelRegion.cs` so that T015 passes
- [X] T021 [P] Define the `IPxrCodec` contract and `PxrEncodeOptions` exactly as in contracts/extension-interfaces.md → IPxrCodec in `src/Pxr.Codec/IPxrCodec.cs`, with a README stating that no implementation exists until the authoritative spec is supplied (DEP-001) in `src/Pxr.Codec/README.md`
- [X] T022 [P] Write the abstract `PxrCodecConformanceTests` (round-trip pixel equality, byte-identical repeat encodes, decoding of every vector file in `tests/fixtures/pxr-vectors/`), skipped with reason "DEP-001: PXR spec/vectors not supplied" when the vectors folder is empty, in `tests/Pxr.Tests/Conformance/PxrCodecConformanceTests.cs`
- [X] T023 [P] Implement primitives `MonotonicTimestamp` (µs), `Point2`, `Point3`, `IntRect`, `RectF` in `src/AirLearning.Core/Primitives/`
- [X] T024 Implement the coordinate spaces and transforms `CoordinateSpace` enum, `DisplayTransform` (crop, scale, letterbox, mirror; shared by video and trail) and `WritingCanvasTransform` (calibrated region, writer's-perspective mirroring) in `src/AirLearning.Core/Coordinates/` so that T016 passes
- [X] T025 [P] Document every coordinate space and transform from data-model.md §8 with worked numeric examples in `docs/coordinate-systems.md`
- [X] T026 [P] Implement `ParentConfiguration` (all fields from data-model.md §6, `diagnosticsOptIn=false` default, no child-identifying fields, `remoteHoldMs` default 250) and the `ISettingsStore` and `ISecretStore` (protected storage for the companion pairing secret; never part of ParentConfiguration) interfaces in `src/AirLearning.Core/Settings/`, plus the `LearningModeId` enum (FreeWriting, Guided, Alphabet, Number, Tracing, ParentAssisted) in `src/AirLearning.Core/Session/LearningModeId.cs`; it lives in Core so `LearningSession` and `ParentConfiguration.mode` can use it without referencing Education
- [X] T027 [P] Implement the aggregate-only diagnostics abstractions `IDiagnosticsSink`, `LatencyHistogram` (p50/p95/p99), `Counter` and `DiagnosticsSnapshot` (no coordinate, frame or image fields), plus the FR-097 event catalogue `DiagnosticEvent` (initialization/capabilities, acquisition fps/drops, tracking loss/recovery, recognition outcome + top-candidate score bucket — never coordinates, speech start/end/error, animation start/end/rendered-count, content activation/validation result, companion connect/auth failure) in `src/AirLearning.Core/Diagnostics/`
- [X] T028 [P] Implement the `DataLifetime` attribute (TransientFrame, TransientAttempt, Session, PersistentSettings, Package) and annotate it on the domain types as they are created; implement `IPrivacyPolicy` (persistence allowed only for PersistentSettings and DiagnosticsSnapshot) in `src/AirLearning.Core/Privacy/`
- [X] T029 Define the camera contracts `ICameraProvider`, `ICameraSession`, `CameraDevice`, `CameraCapabilities`, `CaptureMode`, `CaptureRequest`, `CapturedFrame` (sequence, timestamp, mode, orientation, mirrored, PxrMatrix), `CameraDeviceEvent`, `CaptureStats` and the exceptions `CameraUnauthorizedException`/`CameraDisconnectedException` per contracts/extension-interfaces.md in `src/AirLearning.Capture/Contracts/`
- [X] T030 [P] Define the vision contracts `IInferenceRuntime`, `IInferenceModel`, `ModelDescriptor` (path, sha256, tensor specs), `IHandTracker`, `HandObservation`, `HandTrackingResult`, `IPenStateSource`, `PenSignal`, `RemoteKeyState`, `FingertipObservation` in `src/AirLearning.Vision/Contracts/`
- [X] T031 [P] Define the recognition contracts `IRecognizer` (no expected-answer parameter), `RecognitionInput`, `RecognitionResult`, `RecognitionOutcome`, `RecognitionCandidate`, `RecognitionProfile`, `RecognizedCharacter`, `RecognizedNumber`, `INumberAssembler`, `IScriptPack`, `IStructuralRules`, `ILanguagePack`, `ScriptDefinition`, `ScriptSymbol`, `LanguageDefinition` in `src/AirLearning.Recognition/Contracts/`
- [X] T032 [P] Define the education contracts `ISpeechProvider`, `SpeechDefinition`, `SpeechOptions`, `IFeedbackSequencer`, `FeedbackPlan`, `IAnimationDirector`, `AnimationDefinition`, `AnimationParameters`, `EducationalAssociation` in `src/AirLearning.Education/Contracts/`
- [X] T033 Write `FramePumpTests` (bounded capacity, DropOldest under overload, dropped counter increments, completion propagates disconnect, Stop drains and returns buffers) in `tests/AirLearning.Capture.Tests/FramePumpTests.cs`, then implement `FramePump` on `System.Threading.Channels` in `src/AirLearning.Capture/FramePump.cs`
- [X] T034 [P] Implement test-only doubles `FakeCameraProvider` (plays labelled frame fixtures) and `SyntheticTrajectoryBuilder` in `tests/AirLearning.TestKit/Fakes/`
- [X] T035 [P] Define the trajectory/frame fixture format (JSON: metadata `{source: recorded|synthetic, consentRef?, writerId (pseudonymous), handedness, script, label}` + timestamped points; frames as PNG only for synthetic fixtures) in `tests/fixtures/README.md`, and implement a `FixtureLoader` that rejects fixtures without a `source` label in `tests/AirLearning.TestKit/Fixtures/FixtureLoader.cs`
- [X] T036 [P] Add initial entries to `docs/dependency-register.md` for TizenFX, Microsoft.ML.OnnxRuntime, OpenCvSharp4, xunit, FsCheck, NetArchTest.Rules, BenchmarkDotNet, JsonSchema.Net and the platform APIs Tizen.Security.SecureRepository (with its fallback), Tizen.MachineLearning.Inference and Tizen.Uix.Tts covering Tizen/CPU compatibility, runtime, memory, license, redistribution, offline use, security and maintenance status

**Checkpoint**: Foundation ready. `dotnet test` passes (the PXR conformance suite is skipped with reason DEP-001), and user story work can begin.

---

## Phase 3: User Story 1 - Connect a camera and start a safe TV learning session (Priority: P1) 🎯 MVP

**Goal**: A parent authorizes and selects a real webcam or DSLR (direct, or via the paired companion), sees live video in the native NUI app, and can stop capture immediately.

**Independent Test**: On the declared physical TV, run quickstart.md V1, V2, V3 and V5: consent → select camera → live preview → stop. Both camera configurations are recorded in `docs/capability-matrix.md`.

### Tests for User Story 1 (write first, must fail)

- [X] T037 [P] [US1] Write the abstract `CameraProviderContractTests<TProvider>` (OpenAsync without authorization throws CameraUnauthorizedException; after StopAsync no frames arrive within 500 ms; DisposeAsync returns all pooled buffers; disconnect completes the Frames channel with CameraDisconnectedException; NegotiatedMode reflects the actual mode) in `tests/AirLearning.Capture.Tests/CameraProviderContractTests.cs`, with a concrete subclass for `FakeCameraProvider`
- [X] T038 [P] [US1] Write companion protocol serialization tests (1-byte type + 4-byte length framing; round-trip of every message type in contracts/companion-protocol.md; protocol version mismatch → Error) in `tests/AirLearning.Capture.Tests/CompanionProtocolSerializationTests.cs`
- [X] T039 [P] [US1] Write pairing/auth tests per contracts/companion-protocol.md → Pairing (commit then reveal: a wrong reveal aborts; `PairNonce` never precedes `PairCommit`; the SAS is identical on both sides for the same fingerprint and differs when the TV saw a different (MITM) fingerprint; `PairComplete` never precedes both confirmations; 120 s expiry; 3 aborts → 5-minute lockout; session token timestamp ±60 s; a replayed nonce is rejected; a pinned-fingerprint mismatch is rejected) in `tests/AirLearning.Capture.Tests/CompanionAuthTests.cs`
- [X] T040 [P] [US1] Write session camera lifecycle tests (no capture before authorization; `previewVisible=false` keeps `captureActive=true`; camera stop sets `captureActive=false` and releases frames; the camera indicator state follows `captureActive`) in `tests/AirLearning.Core.Tests/SessionCameraLifecycleTests.cs`

### Implementation for User Story 1

- [X] T041 [P] [US1] Implement the companion protocol message records and binary framing codec for Hello, Capabilities, SelectCamera, CaptureState, PreviewFrame, Observations, Stats, StopCapture, Ping/Pong and Error in `src/AirLearning.Capture/Companion/Protocol/`
- [X] T042 [P] [US1] Implement pairing and session security with .NET `SHA256`/`HMACSHA256`/`RandomNumberGenerator` only (commit-then-reveal numeric-comparison pairing state machine for both roles, SAS derivation, 32-byte pairing secret issuance, session token {timestamp, nonce, HMAC(secret)} with a replay cache, SHA-256 certificate-fingerprint pinning helper) in `src/AirLearning.Capture/Companion/Security/` so that T039 passes
- [X] T043 [US1] Implement `UvcCameraProvider` on the companion with OpenCvSharp `VideoCapture` (discover devices, query and negotiate modes, timestamp frames with a monotonic clock, convert BGR → Rgb24 `PxrMatrix` into pooled buffers, push through `FramePump`) in `src/AirLearning.Companion/Capture/UvcCameraProvider.cs`, with a contract test subclass in `tests/AirLearning.Capture.Tests/UvcCameraProviderContractTests.cs` (skipped when no camera is attached)
- [X] T044 [US1] Implement `HdmiCaptureCameraProvider` (wraps UVC capture adapters listed in companion config `capture-adapters.json`, reports `Category=Dslr/Mirrorless`, `CapturePath=CompanionHdmiUvc`, and never classifies a raw USB DSLR as a webcam) in `src/AirLearning.Companion/Capture/HdmiCaptureCameraProvider.cs`
- [X] T045 [US1] Implement the companion Kestrel server: TLS with a generated self-signed certificate persisted in the companion config dir, `/pair` and `/session` WebSocket endpoints, LAN-only source filter (RFC 1918/link-local), a single active session, HTTP 401 before upgrade on a bad token, and StopCapture/close → acquisition stopped within 500 ms, in `src/AirLearning.Companion/Server/CompanionServer.cs`
- [X] T046 [US1] Implement `PreviewStreamer` (JPEG-encode preview frames at configurable size/quality, keep at most 2 unsent and drop the oldest, send `PreviewFrame{seq, ts}`) in `src/AirLearning.Companion/Server/PreviewStreamer.cs`
- [X] T047 [US1] Implement the companion entry point with the CLI options `--port`, `--list-cameras` and `--config-dir`. During pairing it prints the 6-digit SAS to the console and requires the operator to confirm (y/n), matching the TV's confirmation. Lives in `src/AirLearning.Companion/Program.cs`
- [X] T048 [US1] Implement the TV-side `CompanionCameraProvider : ICameraProvider` (`ClientWebSocket` over wss with `RemoteCertificateValidationCallback` accepting only the pinned fingerprint, pairing secret read via `ISecretStore`, Hello/Capabilities/SelectCamera flow, PreviewFrame and Observations exposed as channels, no plaintext fallback) in `src/AirLearning.Capture/Companion/CompanionCameraProvider.cs`
- [X] T049 [P] [US1] Implement `TizenSettingsStore : ISettingsStore` on `Tizen.Applications.Preference` (ParentConfiguration only; rejects any key holding secret material) in `src/AirLearning.Tizen/Settings/TizenSettingsStore.cs`
- [X] T050 [P] [US1] Implement `TizenSecretStore : ISecretStore` (`Tizen.Security.SecureRepository` DataManager when available, otherwise an encrypted file in the app's private data directory; the chosen backend is reported to diagnostics) in `src/AirLearning.Tizen/Settings/TizenSecretStore.cs`, and record the outcome as decision R10 in `specs/001-pxr-air-learning/research.md`
- [X] T051 [US1] Implement `TizenCameraProvider : ICameraProvider` using `Tizen.Multimedia.Camera` (enumerate devices, check privileges, map failures to explicit `CameraUnauthorizedException` / unsupported errors that are recorded rather than hidden) in `src/AirLearning.Tizen/Camera/TizenCameraProvider.cs`
- [X] T052 [US1] Author `src/AirLearning.Tv/tizen-manifest.xml` with the profile `tv`, the privileges `http://tizen.org/privilege/internet` and `http://tizen.org/privilege/network.get`, and the camera privilege(s) only under an MSBuild condition `EnableDirectCamera=true`; no microphone/recorder privilege
- [X] T053 [US1] Implement the `LearningSession` camera lifecycle (Authorize, StartCapture, StopCapture, HidePreview/ShowPreview, CaptureActive/PreviewVisible properties, StateChanged event) in `src/AirLearning.Core/Session/LearningSession.cs` so that T040 passes
- [X] T054 [US1] Implement the NUI application shell (`NUIApplication` subclass, 1920×1080 window, a screen navigation stack with remote Back handling, the composition root registering only real providers) in `src/AirLearning.Tv/App.cs` and `src/AirLearning.Tv/Navigation/ScreenNavigator.cs`
- [X] T055 [US1] Implement `CameraConsentScreen` (explanation text, Allow / Not now focusable buttons, no capture before Allow) in `src/AirLearning.Tv/Screens/CameraConsentScreen.cs`
- [X] T056 [US1] Implement `CameraSetupScreen` (provider choice Direct/Companion, companion IP entry, pairing screen showing the 6-digit SAS with **Numbers match / Numbers differ** buttons and an interception warning when they differ, capability and negotiated-mode display, human-readable errors and retry) in `src/AirLearning.Tv/Screens/CameraSetupScreen.cs`
- [X] T057 [P] [US1] Implement `CameraIndicator` (icon + text label, bound to `LearningSession.CaptureActive`, never colour-only) in `src/AirLearning.Tv/Views/CameraIndicator.cs`
- [X] T058 [US1] Implement `CameraPreviewView` (decodes companion JPEG frames into an `ImageView` via NUI encoded image buffers, applies `DisplayTransform` for mirrored/non-mirrored/full-screen, and exposes the currently displayed `seq`) in `src/AirLearning.Tv/Views/CameraPreviewView.cs`
- [X] T059 [US1] Implement the direct-path preview binding (camera display bound to the NUI window/overlay, same `DisplayTransform`) in `src/AirLearning.Tizen/Camera/TizenCameraDisplay.cs`
- [ ] T060 [US1] Write the Gate A device protocol (V1 direct-path probe, V2 companion + webcam, V3 companion + DSLR via HDMI-UVC; steps, expected results, evidence to capture) in `tests/device/GateA-camera-acquisition.md`, execute it on the physical hardware, and record the results in `docs/capability-matrix.md`. BLOCKED(DEP-002) for execution
- [ ] T061 [US1] Write the Gate C (Tizen.NUI Live Rendering) device protocol (V5: install the .tpk, launch, consent, preview in mirrored and non-mirrored modes, availability of every remote key in contracts/ui-interaction.md including Play/Pause and OK-hold, SecureRepository availability) in `tests/device/GateC-nui-live-rendering.md`, execute it on the physical TV, and record the results in `docs/capability-matrix.md`. BLOCKED(DEP-002) for execution

**Checkpoint**: The real camera image is visible on the physical TV through at least one path, and capture can be stopped instantly.

---

## Phase 4: User Story 2 - See the actual index-finger drawing appear in real time (Priority: P1)

**Goal**: Track the selected learner's index fingertip and draw the real trail live and aligned with the video, with pen-up/down, undo/clear/cancel and no bridging across tracking loss.

**Independent Test**: quickstart.md V6 and V7 on physical hardware: line, circle and two-stroke "T", parent hand waving, occlusion mid-stroke, capture-to-trail p95 < 150 ms.

### Tests for User Story 2 (write first, must fail)

- [X] T062 [P] [US2] Write `OneEuroFilterTests` (jitter is reduced on static input; a fast direction change is preserved within tolerance; deterministic output) in `tests/AirLearning.Vision.Tests/OneEuroFilterTests.cs`
- [X] T063 [P] [US2] Write `PenStateSourceTests` (pinch hysteresis prevents flicker at the threshold; pinch distance is normalized by hand scale; dwell triggers after the configured ms inside the region only; remote: OK held ≥ `remoteHoldMs` (default 250) gives Down and release gives Up; a shorter press produces no stroke and no Down/Up events) in `tests/AirLearning.Vision.Tests/PenStateSourceTests.cs`
- [X] T064 [P] [US2] Write `ActiveLearnerTrackerTests` (only the locked trackId feeds observations; a second hand is ignored; ambiguity (two hands overlapping the lock) suspends rather than transfers; re-selection requires an explicit parent action) in `tests/AirLearning.Vision.Tests/ActiveLearnerTrackerTests.cs`
- [X] T065 [P] [US2] Write `HandTrackerTests` on labelled synthetic frame fixtures and a stub `IInferenceModel` returning known tensors (landmark 8 becomes the fingertip; low confidence yields no observation; ROI is carried between frames) in `tests/AirLearning.Vision.Tests/HandTrackerTests.cs`
- [X] T066 [P] [US2] Write `InferenceRuntimeConformanceTests` comparing ONNX Runtime landmark outputs to reference outputs stored with the recorded fixtures (ε per landmark) in `tests/AirLearning.Vision.Tests/InferenceRuntimeConformanceTests.cs`
- [X] T067 [P] [US2] Write `AirWritingStateMachineTests` covering every transition in data-model.md §7 (including: tracking loss → StrokeSuspended with no bridging; pen Up does not complete a character; undo/clear/cancel increment the generation; mode/language/learner change cancels the attempt; Pause/Resume; SessionTerminated releases resources) in `tests/AirLearning.Writing.Tests/AirWritingStateMachineTests.cs`
- [X] T068 [P] [US2] Write `StrokeReconstructorTests` (raw and filtered points both retained; a discontinuity creates a new segment with no interpolated points across it; smoothing keeps corners of "L" and "V" within tolerance; derived geometry: length, duration, bbox, closed, self-intersections) in `tests/AirLearning.Writing.Tests/StrokeReconstructorTests.cs`

### Implementation for User Story 2

- [X] T069 [US2] Obtain the palm-detection and hand-landmark models (MediaPipe architecture) in TFLite form, convert them to ONNX, and verify both runs; store them in `models/` with sha256, license, source and tensor specs in `models/MODEL_CARDS.md` and `docs/dependency-register.md`
- [X] T070 [P] [US2] Implement `OnnxInferenceRuntime : IInferenceRuntime` (sha256 and tensor-spec check on load, preallocated input/output buffers, no per-call allocation) in `src/AirLearning.Vision.Onnx/OnnxInferenceRuntime.cs` (shared by companion and tests)
- [X] T071 [P] [US2] Implement `TizenSingleShotRuntime : IInferenceRuntime` using `Tizen.MachineLearning.Inference.SingleShot` with TFLite models, the same sha256/spec checks, in `src/AirLearning.Tizen/Inference/TizenSingleShotRuntime.cs`
- [X] T072 [P] [US2] Implement `FramePreprocessor` (allocation-free resize/letterbox of a `PxrMatrix` or `PixelRegion` into the model input tensor, recording the inverse mapping) in `src/AirLearning.Vision/Preprocessing/FramePreprocessor.cs`
- [X] T073 [P] [US2] Implement `OneEuroFilter` in `src/AirLearning.Core/Filtering/OneEuroFilter.cs` (in Core so that `AirLearning.Writing` can use it without depending on Vision) so that T062 passes
- [X] T074 [US2] Implement `HandTracker : IHandTracker` (palm detection on the full frame or on loss, landmark regression on the tracked ROI, session-local trackIds, confidence gating, landmarks mapped back to NormalizedTracking space) in `src/AirLearning.Vision/Tracking/HandTracker.cs` so that T065 passes
- [X] T075 [US2] Implement `ActiveLearnerTracker` in `src/AirLearning.Vision/Tracking/ActiveLearnerTracker.cs` so that T064 passes
- [X] T076 [P] [US2] Implement `PinchPenSource`, `DwellPenSource` and `RemotePenSource : IPenStateSource` in `src/AirLearning.Vision/Pen/` so that T063 passes
- [X] T077 [US2] Implement the companion `TrackingLoop` (consumes `FramePump`, runs `HandTracker`, sends `Observations{seq, ts, hands}` for every tracked frame sharing `seq` with `PreviewFrame`, reports per-stage latency in `Stats`) in `src/AirLearning.Companion/Tracking/TrackingLoop.cs`
- [X] T078 [US2] Implement `DirectTrackingLoop` for the direct TV path (same pipeline running on the TV with `TizenSingleShotRuntime`, off the UI thread) in `src/AirLearning.Tv/Pipeline/DirectTrackingLoop.cs`
- [X] T079 [US2] Implement `AirWritingStateMachine` (states and transitions from data-model.md §7, configurable completion policy hook, attempt generation counter) in `src/AirLearning.Writing/StateMachine/AirWritingStateMachine.cs` so that T067 passes
- [X] T080 [US2] Implement `StrokeReconstructor` (raw → filtered via OneEuroFilter, segmentation at discontinuities, derived geometry) and the `WritingStroke`/`StrokeCollection` types in `src/AirLearning.Writing/Reconstruction/` so that T068 passes
- [X] T081 [US2] Implement `WritingRegionCalibrator` (parent confirms the region on the preview; produces `WritingCanvasTransform` incl. writer's-perspective mirroring) in `src/AirLearning.Writing/Calibration/WritingRegionCalibrator.cs`
- [ ] T082 [US2] SUPERSEDED on Tizen API 8 (no `VectorGraphics.CanvasView`; research R8 amendment, `RasterTrailView` is primary). Revisit only if a declared TV reports API ≥ 10. Original: Implement `TrailCanvasView` (NUI `CanvasView`, one `Shape` per stroke segment, AddMoveTo at segment start and AddLineTo per point, crayon-like stroke width/caps, points mapped through the same `DisplayTransform` as the preview frame with matching `seq`) in `src/AirLearning.Tv/Views/TrailCanvasView.cs`
- [X] T083 [US2] Implement the fallback `RasterTrailView` (incrementally rasterized RGBA overlay in an `ImageView`, selectable via a setting) in `src/AirLearning.Tv/Views/RasterTrailView.cs`
- [X] T084 [US2] Implement `CalibrationScreen` (shows detected hands, parent selects the learner with the remote, draws and confirms the writing region) in `src/AirLearning.Tv/Screens/CalibrationScreen.cs`
- [X] T085 [US2] Implement `WritingScreen` (preview modes: mirrored / non-mirrored / canvas-only / split / background dimming; trail overlay; pen indicator; learner-lock indicator; remote keys Play/Pause=done (on-screen Done button when the key is absent), OK tap=done except in Remote pen mode, Left=undo, Down=clear, Back=cancel, Red=toggle preview, Green=cycle preview mode, Yellow=pause, Blue=stop camera per contracts/ui-interaction.md; an always-visible key legend labels Play/Pause as "Done" and Yellow as "Pause") in `src/AirLearning.Tv/Screens/WritingScreen.cs`
- [X] T086 [US2] Implement `LatencyTracker` (Ping/Pong clock-offset estimation, capture→trail-visible histogram from frame timestamps, exported to `IDiagnosticsSink`) in `src/AirLearning.Core/Diagnostics/LatencyTracker.cs`
- [ ] T087 [US2] (protocol WRITTEN: tests/device/GateD-tracking-and-trail.md; execution pending) Write the Gate D device protocol (V6, V7; CanvasView vs RasterTrailView frame-rate comparison; p95 latency measurement method) in `tests/device/GateD-tracking-and-trail.md`, execute it on physical hardware, and record the results in `docs/capability-matrix.md`. BLOCKED(DEP-002) for execution

**Checkpoint**: The child's real trail appears live and aligned, with no phantom lines and parent motion ignored.

---

## Phase 5: Feasibility Checkpoint (constitution §4.2)

**Purpose**: Prove on physical hardware that the core interaction is feasible before full-scale work on the remaining stories. Not a user story: it gates Phases 6–14.

- [ ] T088 **Feasibility checkpoint (constitution §4.2)**: consolidate the results of T060 (Gate A), T061 (Gate C), T087 (Gate D) and Gate B status (T105 result, or an owner-approved, documented deviation while DEP-001 is pending) into `docs/feasibility-checkpoint.md`, including the failure investigation and architectural review for any failed gate, and obtain the owner's written sign-off. **All tasks in Phases 6–14 beyond prototype spikes depend on this task.** BLOCKED(DEP-002) via T060, T061, T087

**Checkpoint**: Owner sign-off recorded; full-scale development may proceed, or the documented architectural review starts.

---

## Phase 6: User Story 3 - Recognize actual air-written characters through PXR (Priority: P1)

**Goal**: Rasterize the reconstructed strokes into a PXR character canvas and recognize the symbol from PXR raster evidence plus stroke/temporal evidence, with ranked candidates, explicit rejection and no lesson-answer leakage.

**Independent Test**: Recorded/synthetic labelled trajectory fixtures produce ranked candidates and correct rejection (automated), the PXR round trip passes on live frames (Gate B), and the child's drawing is shown distinct from the canonical glyph.

### Tests for User Story 3 (write first, must fail)

- [X] T089 [P] [US3] Write `CharacterRasterizerTests` (output is a Binary1/Gray8 `PxrMatrix` of the configured size; aspect ratio preserved; translation/scale normalized; stroke thickness normalized; per-component masks; rasterizes filtered strokes only; deterministic) in `tests/AirLearning.Writing.Tests/CharacterRasterizerTests.cs`
- [X] T090 [P] [US3] Write `PointCloudRecognizerTests` (same symbol with reversed stroke direction, different stroke order and 3 different scales yields the same top candidate; output deterministic) in `tests/AirLearning.Recognition.Tests/PointCloudRecognizerTests.cs`
- [X] T091 [P] [US3] Write `RasterFeatureTests` (zoning densities, chain-code direction histogram, connected-component count, hole count for "O"/"8"-like shapes, skeleton endpoints/junctions on known PXR bitmaps) in `tests/AirLearning.Recognition.Tests/RasterFeatureTests.cs`
- [X] T092 [P] [US3] Write `FusionRecognizerTests` (ranked candidates sorted by fused score; below acceptMin → Unknown; top-two margin below marginMin → Uncertain; incomplete-shape heuristics → Incomplete; never returns Accepted when thresholds fail; a sample rotated by 10° is still recognized with the default `orientationToleranceDeg`=15, while a 90°-rotated "N" is **not** normalized into "Z") in `tests/AirLearning.Recognition.Tests/FusionRecognizerTests.cs`
- [X] T093 [P] [US3] Write `NoLessonAnswerLeakTests` (reflection: no `IRecognizer` or `RecognitionInput` member carries an expected/target symbol; a guided session with target "A" fed a "B" fixture produces feedback for B or a retry, never A) in `tests/AirLearning.Recognition.Tests/NoLessonAnswerLeakTests.cs`
- [X] T094 [P] [US3] Write `StaleResultTests` (a result with an outdated attempt generation is discarded after undo/clear/cancel during recognition) in `tests/AirLearning.Writing.Tests/StaleResultTests.cs`

### Implementation for User Story 3

- [X] T095 [US3] Implement `CharacterRasterizer` (filtered strokes → normalized `CharacterCanvas` with a `PxrMatrix` and component masks; anti-aliased Gray8 + thresholded Binary1) in `src/AirLearning.Writing/Rasterization/CharacterRasterizer.cs` so that T089 passes
- [X] T096 [P] [US3] Implement the `$P` point-cloud recognizer (resample to N points, scale/translate normalize, greedy cloud matching) in `src/AirLearning.Recognition/Stroke/PointCloudRecognizer.cs` so that T090 passes
- [X] T097 [P] [US3] Implement the PXR raster feature extractors (zoning, chain-code histogram, connected components, holes, Zhang-Suen skeletonization with endpoints/junctions) operating directly on `PxrMatrix` in `src/AirLearning.Recognition/Raster/` so that T091 passes
- [X] T098 [US3] Implement `RasterKnnRecognizer` (feature vectors vs template canvases, k-NN with distance-based scores) in `src/AirLearning.Recognition/Raster/RasterKnnRecognizer.cs`
- [X] T099 [US3] Implement `TemplateStore` (versioned JSON template sets per script pack containing stroke point lists; raster templates derived by rasterization at load) in `src/AirLearning.Recognition/Templates/TemplateStore.cs`
- [X] T100 [US3] Implement `FusionRecognizer : IRecognizer` (FR-039–FR-045, incl. FR-041 orientation tolerance) (combines PointCloud + RasterKnn + optional script structural rules; weights, thresholds and `orientationToleranceDeg` from `RecognitionProfile` (data-model.md); bounded rotation search) in `src/AirLearning.Recognition/FusionRecognizer.cs` so that T092 and T093 pass
- [X] T101 [US3] Implement `RecognitionCoordinator` (on `CompletionEvaluation` builds the `RecognitionInput`, runs recognition off the UI thread, drops results whose generation is stale, emits the outcome) in `src/AirLearning.Recognition/Session/RecognitionCoordinator.cs` so that T094 passes
- [X] T102 [US3] Implement `ComparisonView` (the child's drawing rendered from strokes and the canonical glyph rendered from a font, side by side and visually labelled differently) in `src/AirLearning.Tv/Views/ComparisonView.cs`
- [X] T103 [US3] Implement the dev-only `FixtureRecorder` tool (records trajectories only — never images — from the companion tracking stream; requires an explicit consent reference; writes labelled `source=recorded` fixtures to `tests/fixtures/recorded/`) in `tools/AirLearning.FixtureRecorder/Program.cs`
- [ ] T104 [US3] Implement `PxrCodec : IPxrCodec` strictly from the authoritative PXR specification so that the T022 conformance suite passes on the supplied vectors, in `src/Pxr.Codec/PxrCodec.cs`. BLOCKED(DEP-001)
- [ ] T105 [US3] (protocol WRITTEN: tests/device/GateB-pxr-integration.md; execution BLOCKED(DEP-001)) Write the Gate B device protocol (V4: run the conformance suite on vectors and on live frames captured from the companion during V2; report pixel equality and determinism) in `tests/device/GateB-pxr-integration.md`, execute it, and record the results in `docs/capability-matrix.md`. BLOCKED(DEP-001)

**Checkpoint**: The recognition engine classifies real drawings from PXR + stroke evidence and rejects when unsure.

---

## Phase 7: User Story 4 - Learn English letters through speech and animation (Priority: P1)

**Goal**: The English pack recognizes all 52 letters and maps them to reviewed names, sounds and associations.

**Independent Test**: English recognition fixture suite with per-letter results, quickstart.md V8–V9 on physical hardware, and the English content package validates. Speech/animation playback comes from US7.

### Tests for User Story 4 (write first, must fail)

- [X] T106 [P] [US4] Write `EnglishPackTests` (52 symbols latn.A–Z and latn.a–z; case preserved, never auto-uppercased; ComposeUnicode correct; O/0 and l/I/1 return Uncertain in Free Writing when the evidence does not separate them) in `tests/AirLearning.Recognition.Tests/English/EnglishPackTests.cs`
- [X] T107 [P] [US4] Write `EnglishRecognitionFixtureTests` running every labelled English fixture and writing a per-letter accuracy/reject table (counts and denominators, recorded vs synthetic shown separately) to `docs/evaluation/english-latest.md` in `tests/AirLearning.Recognition.Tests/English/EnglishRecognitionFixtureTests.cs`

### Implementation for User Story 4

- [X] T108 [US4] Implement `EnglishScriptPack : IScriptPack` (Latn `ScriptDefinition` with 52 symbols, LTR, ComposeUnicode) in `src/AirLearning.Languages.English/EnglishScriptPack.cs`
- [X] T109 [US4] Author English stroke templates (several common printed variants per letter, including single- and multi-stroke forms) in `src/AirLearning.Languages.English/Templates/latn-templates.json`
- [X] T110 [US4] Implement `EnglishLanguagePack : ILanguagePack` (languageId `en`, locales `en-IN`/`en-US`, script Latn, content path `content/en`) in `src/AirLearning.Languages.English/EnglishLanguagePack.cs`
- [X] T111 [P] [US4] Author the English content package draft (52 letters: name speech, sound speech distinct from name, ≥1 association each starting with A/Apple, B/Ball, C/Cat, D/Dog, E/Elephant, F/Fish; `review.status` = `draft`) in `content/en/package.json` conforming to `specs/001-pxr-air-learning/contracts/content-package.schema.json`
- [ ] T112 [US4] (protocol WRITTEN: tests/device/GateE-english.md; execution pending) Write the Gate E device protocol (V8, V9) in `tests/device/GateE-english.md`, execute it on physical hardware, and record the evaluation report in `docs/evaluation/gate-e-english.md`. BLOCKED(DEP-002) for execution

**Checkpoint**: English letters are recognized with per-letter evidence.

---

## Phase 8: User Story 5 - Learn Hindi through genuine Devanagari recognition (Priority: P1)

**Goal**: A script-aware Devanagari pack: headline, matras around consonants, conjuncts, signs, correct Unicode composition and shaped rendering.

**Independent Test**: Devanagari composition and structural-rule tests, Hindi fixture evaluation, and quickstart.md V10 on the TV with correct shaped rendering.

### Tests for User Story 5 (write first, must fail)

- [X] T113 [P] [US5] Write `DevanagariCompositionTests` (क + ि → "कि" with Unicode order U+0915 U+093F even though ि is written to the left; क्ष = क + ् + ष; anusvara/chandrabindu/visarga attach correctly; composed strings are never truncated to one code point) in `tests/AirLearning.Recognition.Tests/Hindi/DevanagariCompositionTests.cs`
- [X] T114 [P] [US5] Write `DevanagariStructuralRuleTests` (shirorekha detected as the top horizontal component; matra components classified by position above/below/before/after the consonant body; component order of writing does not change the result) in `tests/AirLearning.Recognition.Tests/Hindi/DevanagariStructuralRuleTests.cs`
- [X] T115 [P] [US5] Write `HindiRecognitionFixtureTests` (all labelled Hindi fixtures, including similar pairs ब/व, घ/ध, म/भ, प/ष; per-symbol table written to `docs/evaluation/hindi-latest.md`) in `tests/AirLearning.Recognition.Tests/Hindi/HindiRecognitionFixtureTests.cs`

### Implementation for User Story 5

- [ ] T116 [US5] (DRAFT WRITTEN: docs/hindi-inventory.md; approval BLOCKED(DEP-003)) Draft the introductory Hindi inventory (स्वर, व्यंजन, मात्राएँ, common combinations, introductory conjuncts, anusvara/chandrabindu/visarga, Devanagari digits), with columns for educator approval, in `docs/hindi-inventory.md`. Final approval BLOCKED(DEP-003)
- [X] T117 [US5] Implement `DevanagariScriptPack : IScriptPack` (Deva `ScriptDefinition`, symbol kinds Consonant/IndependentVowel/DependentVowelSign/Conjunct/Sign/Digit/Combination, components) from `docs/hindi-inventory.md` in `src/AirLearning.Languages.Hindi/DevanagariScriptPack.cs`
- [X] T118 [US5] Implement `DevanagariStructuralRules : IStructuralRules` (headline detection, component segmentation, matra placement grammar, contribution to fused scores) in `src/AirLearning.Languages.Hindi/Rules/DevanagariStructuralRules.cs` so that T114 passes
- [X] T119 [US5] Implement `DevanagariComposer` (logical components → correct Unicode sequence incl. pre-base matra, virama conjuncts, nasalization signs) in `src/AirLearning.Languages.Hindi/DevanagariComposer.cs` so that T113 passes
- [X] T120 [US5] Author Devanagari stroke templates (alternative valid stroke orders, headline drawn first or last) in `src/AirLearning.Languages.Hindi/Templates/deva-templates.json`
- [X] T121 [US5] Implement `HindiLanguagePack : ILanguagePack` (languageId `hi`, locale `hi-IN`, script Deva, content path `content/hi`) in `src/AirLearning.Languages.Hindi/HindiLanguagePack.cs`
- [X] T122 [P] [US5] Bundle a redistributable Devanagari font (e.g. Noto Sans Devanagari, SIL OFL) in `src/AirLearning.Tv/res/fonts/`, register it with the NUI font client, and record its license in `docs/dependency-register.md`
- [X] T123 [P] [US5] Author the Hindi content package draft (each inventory entry with name, sound and associations incl. अ से अनार, आ से आम, इ से इमली, ई से ईख, उ से उल्लू, क से कबूतर, ख से खरगोश, ग से गमला, च से चम्मच, म से मछली; review fields pending) in `content/hi/package.json`; `review.status` = `draft` until T161
- [ ] T124 [US5] (protocol WRITTEN: tests/device/GateF-hindi.md; execution pending) Write the Gate F device protocol (V10, incl. visual check of shaped rendering of कि, क्ष, ं) in `tests/device/GateF-hindi.md`, execute it, and record the report in `docs/evaluation/gate-f-hindi.md`. BLOCKED(DEP-002, DEP-003) for execution

**Checkpoint**: Hindi characters and combinations are recognized and rendered correctly.

---

## Phase 9: User Story 6 - Write and understand every whole number from 0 through 100 (Priority: P1)

**Goal**: Recognize Western Arabic and Devanagari digits, assemble multi-digit numbers until completion, keep text separate from value, and never clip.

**Independent Test**: The all-values automated test (101 values × 2 scripts), number assembler tests, and quickstart.md V11 on physical hardware.

### Tests for User Story 6 (write first, must fail)

- [X] T125 [P] [US6] Write `NumberAssemblerTests` (1 then 5 → 15 as one number; "१५" → value 15, text "१५"; 100 and १०० → 100; 0/० → 0; 105 → OutOfRange with value 105, not clipped; mixed Latn+Deva → Uncertain; "05" → value 5) in `tests/AirLearning.Recognition.Tests/Numbers/NumberAssemblerTests.cs`
- [X] T126 [P] [US6] Write `AllNumberValuesTests` (for every value 0..100 in Latn and Deva: digit sequence → value → text round trip, and a content entry exists with name and counting count == value) in `tests/AirLearning.Recognition.Tests/Numbers/AllNumberValuesTests.cs`
- [X] T127 [P] [US6] Write `DigitRecognitionFixtureTests` (labelled digit fixtures in both scripts; per-digit table, single-digit vs full-number results reported separately) in `tests/AirLearning.Recognition.Tests/Numbers/DigitRecognitionFixtureTests.cs`
- [X] T128 [P] [US6] Write `DigitSegmenterTests` ("15" with a normal gap gives 2 groups; a "1" drawn with 2 strokes (flag + stem) gives 1 group; touching/overlapping "10" bounding boxes are split by the column-projection valley; an extra-wide gap inside "100" still gives 3 ordered groups; "४" multi-stroke gives 1 group; left-to-right ordering is independent of drawing order) in `tests/AirLearning.Recognition.Tests/Numbers/DigitSegmenterTests.cs`

### Implementation for User Story 6

- [X] T129 [P] [US6] Author digit symbols and stroke templates for `latn.digit.0`–`9` and `deva.digit.0`–`9` in `src/AirLearning.Recognition/Numbers/Templates/digits-latn.json` and `src/AirLearning.Recognition/Numbers/Templates/digits-deva.json`
- [X] T130 [US6] Implement `DigitSegmenter` (cluster strokes into digits by horizontal gaps between stroke bounding boxes relative to median digit width, split touching digits at column-projection valleys; left-to-right order) so that T128 passes in `src/AirLearning.Recognition/Numbers/DigitSegmenter.cs`
- [X] T131 [US6] Implement `NumberAssembler : INumberAssembler` (per-digit recognition via `FusionRecognizer`, script consistency, value computation without clamping, the DEP-010 initial policy from research.md R6 read from configuration) in `src/AirLearning.Recognition/Numbers/NumberAssembler.cs` so that T125 passes
- [X] T132 [US6] Implement `CompletionPolicy` (character idle timeout default 1200 ms, number inter-digit timeout default 1500 ms, remote "done" commit; values from ParentConfiguration) and wire it into `AirWritingStateMachine` in `src/AirLearning.Writing/StateMachine/CompletionPolicy.cs`
- [X] T133 [P] [US6] Author the shared numbers content package (101 values × Latn and Deva: text, English and Hindi number-name speech, counting `{objectId, animationId, count=value, groupSize=10}`, zero explanation for 0) in `content/numbers/package.json`; `review.status` = `draft` until T161
- [ ] T134 [US6] (protocol WRITTEN: tests/device/GateG-numbers.md; execution pending) Write the Gate G device protocol (V11) in `tests/device/GateG-numbers.md`, execute it, and record the report in `docs/evaluation/gate-g-numbers.md`. BLOCKED(DEP-002) for execution

**Checkpoint**: Every number 0–100 is recognized and represented correctly in both scripts.

---

## Phase 10: User Story 7 - Receive engaging, accurate, replayable learning feedback (Priority: P1)

**Goal**: Validated content drives synchronized offline speech, canonical glyph and animation for the actual recognized identity/value, with replay and no overlapping speech.

**Independent Test**: Feed verified recognition results into the knowledge engine, then observe actual audio and animation on the TV offline (quickstart.md V12). Automated validator, sequencer and count tests pass.

### Tests for User Story 7 (write first, must fail)

- [X] T135 [P] [US7] Write `ContentPackageValidatorTests` (schema violations rejected; missing audio for a recognizable symbol rejected; counting count ≠ value rejected; sha256 mismatch rejected; `redistributable=false` rejected; unknown symbolId rejected; `review.status`=`approved` without reviewers/date rejected; a `draft` package validates but activation is refused with a diagnostic; an approved valid package passes and activates) in `tests/AirLearning.Education.Tests/ContentPackageValidatorTests.cs`
- [X] T136 [P] [US7] Write `FeedbackSequencerTests` with a test-only `FakeSpeechProvider` (a new plan cancels/queues the previous one; replay restarts cleanly; no two utterances overlap; completion is reported only after the provider signals playback end) in `tests/AirLearning.Education.Tests/FeedbackSequencerTests.cs`
- [X] T137 [P] [US7] Write `KnowledgeEngineTests` (association, speech, canonical glyph and animation in a FeedbackPlan all reference the same symbolId/value; selecting a different association keeps the identity; Uncertain results produce only reviewed retry phrases) in `tests/AirLearning.Education.Tests/KnowledgeEngineTests.cs`
- [X] T138 [P] [US7] Write `CountingPlannerTests` (for every value 0..100 the planned object count equals the value; groups of 10 sum to the value; 0 produces the zero explanation and no objects; place-value decomposition of every value 0..100 gives tens×10 + ones = value, e.g. 37 → 3 tens + 7 ones) in `tests/AirLearning.Education.Tests/CountingPlannerTests.cs`
- [X] T139 [P] [US7] Write `CountingSceneTests` (the platform-free `CountingSceneBuilder` output has exactly `value` object placements for 0..100, grouped as planned; a test-only `RecordingSceneRenderer` implementing `ISceneRenderer` confirms that the animation director renders exactly the scene's objects and reports that count) in `tests/AirLearning.Education.Tests/CountingSceneTests.cs`
- [X] T140 [P] [US7] Write `SessionOrchestratorTests` with fakes (completion → recognition → knowledge engine → feedback sequencer for the active mode/language; a stale-generation result never reaches feedback; a mode/language change mid-feedback cancels cleanly; Guided mode compares to the target only after recognition) in `tests/AirLearning.Education.Tests/SessionOrchestratorTests.cs`

### Implementation for User Story 7

- [X] T141 [US7] Implement `ContentPackageLoader` and `ContentPackageValidator` (JSON Schema validation with JsonSchema.Net against `specs/001-pxr-air-learning/contracts/content-package.schema.json`, linked (not copied) into the assembly as an `EmbeddedResource` from `src/AirLearning.Education/AirLearning.Education.csproj`, plus the cross-reference, hash, count and coverage rules) in `src/AirLearning.Education/Content/` so that T135 passes. It reports activatability (`review.status` = `approved`, FR-076, §4.7); activation itself is owned by `ContentPackageRegistry` (T143)
- [X] T142 [US7] Write `ContentPackageRegistryTests` (Valid + approved → Active; Invalid → never Active; Valid draft → activation refused with diagnostic "not activatable: draft" and the previous Active package stays in use; the KnowledgeEngine only ever sees Active packages) in `tests/AirLearning.Education.Tests/ContentPackageRegistryTests.cs`
- [X] T143 [US7] Implement the core `ContentPackageRegistry` (Unvalidated → Valid/Invalid → Active; activation requires Valid **and** `review.status` = `approved`; the single owner of activation, used by the KnowledgeEngine) in `src/AirLearning.Education/Content/ContentPackageRegistry.cs` so that T142 passes
- [X] T144 [US7] Implement the validator CLI (args: package dirs; output Valid/Invalid with diagnostics; non-zero exit on Invalid) in `tools/AirLearning.ContentValidator/Program.cs`
- [X] T145 [US7] Implement `KnowledgeEngine` (RecognitionResult + mode + language → FeedbackPlan from the active validated packages only) in `src/AirLearning.Education/Knowledge/KnowledgeEngine.cs` so that T137 passes
- [X] T146 [US7] Implement `FeedbackSequencer : IFeedbackSequencer` in `src/AirLearning.Education/Feedback/FeedbackSequencer.cs` so that T136 passes
- [X] T147 [US7] Implement `CountingPlanner` (counts, groups of 10, place-value decomposition) and the platform-free `CountingSceneBuilder` + `ISceneRenderer` seam in `src/AirLearning.Education/Feedback/` so that T138 and T139 pass
- [X] T148 [P] [US7] Implement `RecordedAudioSpeechProvider : ISpeechProvider` (plays packaged audio assets with Tizen.Multimedia, applies volume/rate, completes on the player's playback-completed event) in `src/AirLearning.Tizen/Speech/RecordedAudioSpeechProvider.cs`
- [X] T149 [P] [US7] Implement `TizenTtsSpeechProvider : ISpeechProvider` (`Tizen.Uix.Tts` client; `CanSpeak` only when `ttsAllowed` and a matching voice exists; logs the supported voices to diagnostics for the capability matrix) in `src/AirLearning.Tizen/Speech/TizenTtsSpeechProvider.cs`
- [X] T150 [US7] Implement `NuiAnimationDirector : IAnimationDirector` (ObjectEntrance, Counting grid with grouping, PlaceValue (tens rods and ones units shown beside the written numeral, FR-062), LetterAnimate, StrokeDemo visibly labelled as a demonstration, Reinforcement; reduced-motion variants; no flashing > 3 Hz; renders through `ISceneRenderer` and reports the rendered object count) in `src/AirLearning.Tv/Animation/NuiAnimationDirector.cs`
- [X] T151 [US7] Implement `FeedbackOverlay` (hosts ComparisonView + animation + replay on remote Up; plays the FeedbackPlan through the sequencer and animation director) in `src/AirLearning.Tv/Views/FeedbackOverlay.cs`
- [X] T152 [US7] Write `FreeWritingModeTests` (no target exists; an Accepted result yields that result's own feedback plan; Uncertain/Unknown/Incomplete/OutOfRange yield only reviewed retry or explanation phrases; never references a lesson answer) in `tests/AirLearning.Education.Tests/FreeWritingModeTests.cs`
- [X] T153 [US7] Implement `FreeWritingMode : ILearningMode` (using `LearningModeId` from Core, T026) in `src/AirLearning.Education/Modes/FreeWritingMode.cs` so that T152 passes
- [X] T154 [US7] Implement `SessionOrchestrator` (the single owner of the learning loop: AirWritingStateMachine → RecognitionCoordinator → active `ILearningMode` → KnowledgeEngine → FeedbackSequencer/IAnimationDirector, with diagnostics events) in `src/AirLearning.Education/Session/SessionOrchestrator.cs` so that T140 passes, and wire it in the composition root `src/AirLearning.Tv/App.cs` with `FreeWritingMode` (T153) as the default mode; the remaining modes are registered in US8
- [X] T155 [P] [US7] Document the audio recording and native-speaker validation workflow, asset naming, hashing and licensing in `content/README.md`
- [ ] T156 [US7] BLOCKED(needs native English voice talent; workflow in content/README.md) Record the English audio assets (52 letter names, letter sounds distinct from names, association phrases, encouragement/retry phrases) with a native English speaker as normalized 16-bit 48 kHz WAV/OGG in `content/en/audio/`, and add their sha256, license and owner to `content/en/package.json`
- [ ] T157 [US7] BLOCKED(DEP-003; needs native Hindi voice talent) Record the Hindi audio assets (every inventory entry: name, sound, association phrase such as "अ से अनार", Hindi number names 0–100, encouragement/retry phrases) with a native Hindi speaker in `content/hi/audio/` and `content/numbers/audio/hi/`, and add hashes and licenses to the packages. Depends on T116 (DEP-003)
- [ ] T158 [US7] BLOCKED(needs native English voice talent) Record the English number names 0–100 in `content/numbers/audio/en/` and add hashes and licenses to `content/numbers/package.json`
- [ ] T159 [US7] BLOCKED(needs licensed artwork; TV draws procedural placeholder shapes meanwhile) Produce or license the object images and animation assets for every association and counting object (apple, ball, cat, अनार, आम, sun, birds, stars, balloons …), each redistributable and offline, in `content/*/animations/`, with license, owner and sha256 in the packages and `docs/dependency-register.md`. Not parallel with T156–T158: all of them update the `content/*/package.json` files
- [ ] T160 [US7] PARTIAL(scripts/gen_demos.py: 52 English, 48 Hindi bases, 20 digits generated from draft templates; standalone matra/sign demos and educator stroke-order review pending) Author stroke-order demonstration data (timed point paths, labelled `demonstration`) for every English letter, every Hindi inventory symbol and every digit in both scripts in `content/en/demos/`, `content/hi/demos/` and `content/numbers/demos/`, referenced from the packages. Not parallel with T156–T158: all of them update the `content/*/package.json` files
- [ ] T161 [US7] BLOCKED(DEP-007 reviewers; depends on T156–T160) Conduct and record the educator and native-speaker review of all three content packages (associations, pronunciation, sound vs name, cultural appropriateness, demos): set each package's `review` block to `status: approved` with educational and language reviewer roles and `reviewedAt`, and log findings and corrections in `docs/content-review.md`. Constitution §4.7; DEP-007. Depends on T156–T160
- [ ] T162 [US7] (protocol WRITTEN: tests/device/GateH-feedback.md; execution BLOCKED) Write the Gate H device protocol (V12 plus TTS voice enumeration) in `tests/device/GateH-feedback.md`, execute it, and record the results in `docs/capability-matrix.md`. Runs in Free Writing mode (T153). Depends on T161 (validated content); BLOCKED(DEP-002) for execution

**Checkpoint**: Every accepted result produces matching, non-overlapping speech and animation offline.

---

## Phase 11: User Story 9 - Learn privately, safely and offline (Priority: P1)

**Goal**: Prove and enforce no unauthorized capture, no persisted child data, a secure companion, offline core operation and non-shaming feedback.

**Independent Test**: quickstart.md V13–V15 (offline, unauthorized access, storage inspection), and the automated privacy and security tests pass.

### Tests for User Story 9 (write first, must fail)

- [X] T163 [P] [US9] Write `PersistenceAuditTests` (run a scripted session with fakes, then scan the app data directory: only settings and aggregate diagnostics files exist; no images, PXR files, trajectories or audio) in `tests/AirLearning.Core.Tests/PersistenceAuditTests.cs`
- [X] T164 [P] [US9] Write `CompanionSecurityContractTests` against an in-process `CompanionServer` (no token → 401 with zero media bytes; wrong pinned fingerprint → client refuses; non-LAN source → rejected; second concurrent TV session → rejected) in `tests/AirLearning.Capture.Tests/CompanionSecurityContractTests.cs`
- [X] T165 [P] [US9] Write `OfflineResourceTests` (every model, content package, audio asset and font resolves from local package paths; no code path in core learning issues an HTTP request — verified by a throwing `HttpMessageHandler`) in `tests/AirLearning.Education.Tests/OfflineResourceTests.cs`
- [X] T166 [P] [US9] Write `DiagnosticsPrivacyTests` (reflection: `DiagnosticsSnapshot` and every type reachable from it contain no Point/Pxr/image/landmark fields) in `tests/AirLearning.Core.Tests/DiagnosticsPrivacyTests.cs`
- [X] T167 [P] [US9] Write `ManifestPrivilegeTests` (parse `src/AirLearning.Tv/tizen-manifest.xml`: no recorder/microphone privilege; the camera privilege appears only under the EnableDirectCamera condition) in `tests/AirLearning.Architecture.Tests/ManifestPrivilegeTests.cs`

### Implementation for User Story 9

- [X] T168 [US9] Implement `SessionResourceManager` (on camera stop, session termination or attempt end: drain FramePump, return pooled buffers, clear attempt strokes and canvases per DataLifetime) in `src/AirLearning.Core/Session/SessionResourceManager.cs` so that T163 passes
- [X] T169 [US9] Implement the companion-side privacy guards (no disk writes of frames or landmarks; stop capture within 500 ms when the session closes; LAN-only listener binding) in `src/AirLearning.Companion/Server/CompanionServer.cs` so that T164 passes
- [X] T170 [P] [US9] Author the reviewed non-shaming encouragement, instruction and retry phrases (English and Hindi) in the `phrases` sections of `content/en/package.json` and `content/hi/package.json`
- [ ] T171 [US9] (protocol WRITTEN: tests/device/GateI-privacy-offline.md; execution BLOCKED) Write the Gate I privacy/offline device protocol (V13, V14 with packet capture, V15 storage inspection on TV and companion) in `tests/device/GateI-privacy-offline.md`, execute it, and record the results in `docs/capability-matrix.md`. BLOCKED(DEP-002) for execution

**Checkpoint**: The privacy and offline guarantees are proven by tests and device inspection.

---

## Phase 12: User Story 11 - Recover from faults and verify the physical learning system (Priority: P1)

**Goal**: Recover safely from camera, companion and overload faults, and document 60-minute physical performance against the NFR targets.

**Independent Test**: quickstart.md V16–V17 on reference hardware, and the automated fault tests pass.

### Tests for User Story 11 (write first, must fail)

- [X] T172 [P] [US11] Write `DisconnectMidStrokeTests` (camera disconnect during StrokeInProgress → StrokeSuspended/RecoverableError, no points appended after disconnect, no bridging on recovery) in `tests/AirLearning.Writing.Tests/DisconnectMidStrokeTests.cs`
- [X] T173 [P] [US11] Write `OverloadTests` (producer at 60 fps vs consumer at 10 fps for 60 s simulated: queue length bounded, dropped counter > 0, after warm-up managed-heap growth extrapolates to ≤ 5 MB/hour (NFR-007 threshold, research.md R12), no observation fabricated for dropped frames) in `tests/AirLearning.Capture.Tests/OverloadTests.cs`
- [X] T174 [P] [US11] Write `CompanionReconnectTests` (network loss → RecoverableError; reconnect succeeds only with the same pinned fingerprint; stale preview frames are not displayed after reconnect) in `tests/AirLearning.Capture.Tests/CompanionReconnectTests.cs`

### Implementation for User Story 11

- [X] T175 [US11] Implement `RecoveryDialog` (explains camera/companion/overload errors in friendly language and offers Retry, Choose camera and Stop) in `src/AirLearning.Tv/Screens/RecoveryDialog.cs`
- [X] T176 [US11] Implement application lifecycle handling (OnPause/OnTerminate stop capture and release resources; OnResume never re-enables the camera without the consent state; no silent restart of capture) in `src/AirLearning.Tv/App.cs`
- [X] T177 [US11] Implement `DiagnosticsScreen` (fps, dropped frames, per-stage latency percentiles, memory trend, recognition outcome counts; aggregates only) in `src/AirLearning.Tv/Screens/DiagnosticsScreen.cs`
- [X] T178 [P] [US11] Implement BenchmarkDotNet benchmarks for PxrMatrix operations, FramePreprocessor, CharacterRasterizer, PointCloudRecognizer, RasterKnnRecognizer and FusionRecognizer in `tests/AirLearning.Benchmarks/`
- [ ] T179 [US11] (protocol WRITTEN: tests/device/GateI-performance.md; execution BLOCKED) Write the Gate I performance device protocol (V16 60-minute soak with the NFR-007 acceptance threshold: ≤ 5 MB/hour steady-state growth after a 10-minute warm-up, measured as managed heap + RSS with a fitted linear trend; V17 fault injection; method and sample sizes per DEP-009) in `tests/device/GateI-performance.md`, execute it, and record NFR-001–007 results in `docs/evaluation/gate-i-performance.md`. BLOCKED(DEP-002) for execution
- [ ] T180 [US11] (protocol WRITTEN: tests/device/Tracking-reliability.md; execution BLOCKED) Write and execute the tracking-reliability evaluation protocol for FR-026 (quickstart.md V20: lighting levels incl. backlit, skin-tone groups with consenting participants, backgrounds, hand sizes, sleeves; per-condition tracking-loss rate, fingertip jitter, false pen-down rate) in `tests/device/Tracking-reliability.md`, and report the results in `docs/evaluation/tracking-reliability.md`. Requires authorized participants (DEP-008); BLOCKED(DEP-002) for execution

**Checkpoint**: The system recovers from faults, and physical performance evidence is documented.

---

## Phase 13: User Story 8 - Choose a learning mode and configure a parent-assisted experience (Priority: P2)

**Goal**: All six learning modes, parent settings, alternative pen controls and accessibility settings.

**Independent Test**: quickstart.md V18 on the TV (each mode, dwell and remote pen alternatives, settings changes), and the automated mode tests pass.

### Tests for User Story 8 (write first, must fail)

- [X] T181 [P] [US8] Write `LearningModeTests` (Guided compares the recognized result to the target only after recognition; Tracing outline data is never merged into the child's strokes; Alphabet/Number exercise inventories follow the language; Parent-Assisted actions never create strokes) in `tests/AirLearning.Education.Tests/LearningModeTests.cs`
- [X] T182 [P] [US8] Write `SettingsChangeTests` (changing language, mode, camera, learner or writing region mid-attempt cancels the attempt via generation++, and the new settings apply to the next attempt) in `tests/AirLearning.Education.Tests/SettingsChangeTests.cs`

### Implementation for User Story 8

- [X] T183 [US8] Implement the remaining mode controllers `GuidedMode`, `AlphabetMode`, `NumberMode`, `TracingMode`, `ParentAssistedMode` behind `ILearningMode` (FreeWritingMode already exists from T153) and register them in `src/AirLearning.Tv/App.cs`; files in `src/AirLearning.Education/Modes/` so that T181 passes
- [X] T184 [US8] Implement `ExerciseCatalog` (ordered exercises per language and difficulty from the active content packages) in `src/AirLearning.Education/Modes/ExerciseCatalog.cs`
- [X] T185 [US8] Implement `ModeSelectScreen` (six large focusable tiles + language choice) in `src/AirLearning.Tv/Screens/ModeSelectScreen.cs`
- [X] T186 [US8] Implement `ParentSettingsScreen` (every FR-079 setting incl. pen mechanism Pinch/Dwell/Remote with the remote-hold threshold (150–600 ms), sensitivity, tolerance, volume, rate, duration, reduced motion, high contrast, privacy; reachable from every screen via Menu) in `src/AirLearning.Tv/Screens/ParentSettingsScreen.cs`
- [X] T187 [US8] Implement `TracingOutlineView` (outline rendered from the canonical glyph in a distinct style beneath the child's trail) in `src/AirLearning.Tv/Views/TracingOutlineView.cs`
- [X] T188 [US8] Implement `AccessibleTheme` (≥ 32 px body / ≥ 48 px primary text at 1080p, contrast ≥ 4.5:1 and ≥ 7:1 for feedback, high-contrast variant, icon+text indicators) and remote key remapping in `src/AirLearning.Tv/Theme/AccessibleTheme.cs`
- [X] T189 [US8] Implement the session-duration limit and the pause/resume and terminate flows (FR-083; camera stop stays per FR-086) that distinguishes pause from camera shutdown in `src/AirLearning.Core/Session/LearningSession.cs`
- [ ] T190 [US8] (protocol WRITTEN: tests/device/Modes-and-parent-controls.md; execution BLOCKED) Write the modes and parent-controls device protocol (V18) in `tests/device/Modes-and-parent-controls.md`, execute it, and record the results in `docs/capability-matrix.md`. BLOCKED(DEP-002) for execution

**Checkpoint**: All six modes and the parent controls work on the TV.

---

## Phase 14: User Story 10 - Extend languages and educational material without rewriting the engine (Priority: P2)

**Goal**: Prove that the language/script/content extension contracts work without touching the camera, PXR, stroke or session code.

**Independent Test**: quickstart.md V19: an isolated RTL test script pack with multi-code-point graphemes flows through unchanged core libraries, a content update activates without code change, and the English/Hindi regressions pass.

### Tests for User Story 10 (write first, must fail)

- [X] T191 [P] [US10] For FR-047/FR-048, create test-only `TestScriptRtlPack` (RTL direction, a logical character made of 3 code points, its own trivial recognizer) and `TestScriptVerticalPack` (top-to-bottom direction) and write `ExtensionPackTests` asserting it registers, recognizes and composes without any change to Capture/Vision/Writing/Pxr assemblies, in `tests/AirLearning.Recognition.Tests/Extensibility/`
- [X] T192 [P] [US10] Write `ContentUpdateTests` (activating a newer Valid package version changes the selected association; an Invalid newer version is rejected and the previous Active package stays in use; a newer Valid **draft** version is refused and the previous Active package stays in use) in `tests/AirLearning.Education.Tests/ContentUpdateTests.cs`
- [X] T193 [P] [US10] Write `ExtensibilityRulesTests` (Languages.* assemblies reference only Recognition/Core/Pxr.Core contracts, never Capture, Vision, Companion or Tizen) in `tests/AirLearning.Architecture.Tests/ExtensibilityRulesTests.cs`

### Implementation for User Story 10

- [X] T194 [US10] Implement `LanguagePackRegistry` (discovers and registers `ILanguagePack`/`IScriptPack` implementations, validates them, exposes them by languageId/scriptId) in `src/AirLearning.Recognition/Packs/LanguagePackRegistry.cs`
- [X] T195 [US10] Extend `ContentPackageRegistry` (from T143) with version supersession: Active → Superseded only when a newer package is Valid **and** approved (data-model.md §7), in `src/AirLearning.Education/Content/ContentPackageRegistry.cs`, so that T192 passes
- [X] T196 [P] [US10] Write the extension guide (adding a script pack, language pack and content package; required tests; review steps) in `docs/extending-languages.md`

**Checkpoint**: New languages and content can be added through the contracts alone.

---

## Phase 15: Polish & Cross-Cutting Concerns

**Purpose**: Improvements that affect multiple user stories

- [X] T197 [P] Complete `docs/dependency-register.md` for every package, model, font and content asset actually used (verify there are no unlisted dependencies via `dotnet list package --include-transitive`)
- [ ] T198 [P] (PARTIAL: gate table, declared configuration and limitations written; hardware results BLOCKED DEP-002) Complete `docs/capability-matrix.md` with all gate results, limitations and the declared supported configuration(s)
- [ ] T199 (BLOCKED DEP-008; synthetic per-script reports exist in docs/evaluation/*-latest.md) Produce the consolidated recognition evaluation report per spec → Recognition Evaluation Protocol (per-symbol, per-script and per-category accuracy, false accept/reject, unknown rejection, counts and denominators, recorded vs synthetic) in `docs/evaluation/release-recognition-report.md`. Requires authorized real-world data (DEP-008)
- [X] T200 Profile and optimize the hot paths identified by T178 and the on-device diagnostics (eliminate per-frame allocations in FramePreprocessor, HandTracker and the trail views) across `src/AirLearning.Vision/` and `src/AirLearning.Tv/Views/`
- [X] T201 [P] Security review of the companion (TLS configuration, token replay, certificate storage permissions, LAN filter) with findings recorded in `docs/security-review.md`
- [ ] T202 (BLOCKED: hardware; hands-on steps in docs/tv-testing-guide.md) Run the full quickstart.md validation (sections 2–5, V1–V20) on the declared hardware and update all evidence documents. BLOCKED(DEP-001, DEP-002, DEP-003) until those inputs exist
- [X] T203 Produce the FR-092 child-privacy, data-protection and TV-distribution assessment in `docs/privacy-assessment.md` covering: target release jurisdictions (e.g. India DPDP Act 2023 for children's data, plus COPPA/GDPR-K if distributed there); Samsung Seller Office / TV app content and privacy policy requirements; camera-consent wording; a data-flow inventory (TV, companion, LAN); retention; a parental notice; findings and remediation. DEP-011; must be reviewed by the owner before release
- [ ] T204 (PRELIMINARY audit written in docs/release-audit.md: NOT releasable until the gates and DEPs are done; final audit and sign-off pending) Perform the release audit against constitution §4.5 (no mocks, synthetic data or emulator results used as production fulfillment; Gates A–I reviewed) and the all-24-principles compliance review in `docs/release-audit.md`. Depends on T203
- [X] T205 [P] Update `README.md` with the product description, architecture overview, build/run instructions (link to quickstart.md) and a status table of Gates A–I

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies; can start immediately (T007 TFM is provisional until DEP-002)
- **Foundational (Phase 2)**: Depends on Setup; BLOCKS all user stories
- **User stories (Phases 3–4, 6–14)**: All depend on Foundational
- **Feasibility checkpoint (Phase 5, T088)**: Phases 6–14 MAY run prototype spikes earlier, but no task in them is marked complete, and no full-scale work starts, until T088 is signed off (constitution §4.2). Exception: the Gate B tasks T104–T105 are feasibility work themselves and run as soon as DEP-001 arrives. A failed gate triggers investigation and architectural review, not continued development
- **Polish (Phase 15)**: Depends on all stories being complete

### User Story Dependencies

| Story | Depends on | Why / independent test path |
|-------|------------|-----------------------------|
| US1 (P1) Camera & session | Foundational | Standalone |
| US2 (P1) Live trail | US1 for physical frames | Logic is testable with fixtures and FakeCameraProvider; Gate D needs US1 |
| US3 (P1) PXR recognition | Foundational; **T088 checkpoint**; US2 strokes for live use | Fully testable on labelled trajectory fixtures; Gate B BLOCKED(DEP-001) |
| US4 (P1) English | US3 recognizer | Recognition + content testable without US7; audible feedback comes with US7 |
| US5 (P1) Hindi | US3 recognizer | Same as US4; inventory BLOCKED(DEP-003) |
| US6 (P1) Numbers | US3 recognizer | Same as US4 |
| US7 (P1) Feedback | T088; content packages from US4/US5/US6; audio needs the T116 inventory | Testable by feeding verified results directly (spec independent test) |
| US9 (P1) Privacy & offline | US1 (companion), US7 (content resources) | Automated tests run with fakes; device protocol needs US1 |
| US11 (P1) Fault recovery | US1, US2 | Automated fault tests with fakes |
| US8 (P2) Modes & parent controls | US3 + US7 | Modes orchestrate recognition and feedback |
| US10 (P2) Extensibility | US3, US7 | Uses the pack and content contracts |

### Within Each User Story

- Tests are written first and MUST fail before implementation
- Contracts/types before services, services before UI, UI before device protocol
- The device protocol (gate evidence) is the final task of each story

### Parallel Opportunities

- Setup: T003, T004, T009–T013 in parallel after T001–T002
- Foundational: all test tasks T014–T017 together; contract definitions T021, T029–T032 together; T023, T025–T028, T034–T036 together
- Once US3 exists, **US4, US5 and US6 can proceed in parallel** (separate packs/files), and US7 can proceed in parallel with them
- Companion work (T043–T047, T070, T077) and TV work (T049–T059, T071, T078, T082–T085) can be split between developers

---

## Parallel Example: User Story 1

```bash
# Tests first, together:
Task: "T037 CameraProviderContractTests in tests/AirLearning.Capture.Tests/CameraProviderContractTests.cs"
Task: "T038 CompanionProtocolSerializationTests in tests/AirLearning.Capture.Tests/CompanionProtocolSerializationTests.cs"
Task: "T039 CompanionAuthTests in tests/AirLearning.Capture.Tests/CompanionAuthTests.cs"
Task: "T040 SessionCameraLifecycleTests in tests/AirLearning.Core.Tests/SessionCameraLifecycleTests.cs"

# Then independent building blocks, together:
Task: "T041 Companion protocol messages in src/AirLearning.Capture/Companion/Protocol/"
Task: "T042 Pairing and session security in src/AirLearning.Capture/Companion/Security/"
Task: "T057 CameraIndicator in src/AirLearning.Tv/Views/CameraIndicator.cs"
```

## Parallel Example: User Stories 4, 5 and 6 (after US3)

```bash
Task: "T108 EnglishScriptPack in src/AirLearning.Languages.English/EnglishScriptPack.cs"
Task: "T117 DevanagariScriptPack in src/AirLearning.Languages.Hindi/DevanagariScriptPack.cs"
Task: "T130 DigitSegmenter in src/AirLearning.Recognition/Numbers/DigitSegmenter.cs"
Task: "T111 English content in content/en/package.json"
Task: "T123 Hindi content in content/hi/package.json"
Task: "T133 Numbers content in content/numbers/package.json"
```

---

## Implementation Strategy

### MVP First (User Story 1 = feasibility proof)

1. Complete Phase 1 (Setup) and Phase 2 (Foundational)
2. Complete Phase 3 (US1): a real camera image on the physical TV, via the companion and/or direct path
3. **STOP and VALIDATE**: run Gate A (T060) and Gate C (T061) on hardware. If they fail, run the
   documented investigation and architectural review (§4.2) before going further
4. Add US2 (Gate D) immediately after: together with US1 it proves the core interaction is feasible
5. **Feasibility checkpoint T088 (Phase 5)**: the owner signs off Gates A–D (Gate B by deviation
   until DEP-001) before full-scale work on US3 onward. Because Gates A, C and D need the physical
   TV, **naming the TV model and firmware (DEP-002) is on the critical path** for everything after
   Phase 4

### Incremental Delivery

1. Setup + Foundational → foundation ready
2. US1 → Gates A/C → demo the live camera on the TV
3. US2 → Gate D → demo the live air-writing trail
4. US3 → recognition engine (Gate B as soon as DEP-001 arrives)
5. US4 / US5 / US6 in parallel → Gates E / F / G
6. US7 → Gate H → the first complete learning loop (write → recognize → hear/see)
7. US9 + US11 → Gate I
8. US8 → all modes and parent controls; US10 → extensibility proof
9. Polish → release audit

### Parallel Team Strategy

- Developer A: companion (capture, server, tracking loop)
- Developer B: TV app (NUI screens, preview, trail, animation)
- Developer C: core libraries (PXR, writing, recognition, number assembler)
- Educator/content owner: inventories, content packages, audio recording and review (DEP-003, DEP-007)

---

## Notes

- [P] tasks = different files, no dependencies on incomplete tasks
- The [Story] label maps each task to its user story for traceability
- BLOCKED tasks can be prepared (protocols written) but not completed until their DEP input exists
- Never record a fake, synthetic or emulator result as a gate pass (§4.5)
- Commit after each task or logical group; stop at any checkpoint to validate the story independently
