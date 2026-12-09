# Data Model: PXR Air Learning Engine — Initial Release

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md) | **Date**: 2026-12-09

These are the logical domain types for the spec's Key Entities (constitution §3.2). Field types
are conceptual (`int`, `float`, `bytes`, `enum`, `ref`). The C# shapes are decided in
implementation.

**Lifetime classes**: Every entity is one of:
- **Transient-frame**: released as soon as the frame is processed.
- **Transient-attempt**: released when the attempt ends or is cancelled.
- **Session**: released at session end.
- **Persistent-settings**: stored on device, no child data.
- **Package**: read-only content.

Nothing holding child imagery or movement is ever Persistent (Principle XIX).

---

## 1. Pixels and frames

### PxrMatrix — *Transient-frame / Transient-attempt* — `Pxr.Core`
| Field | Type | Rules |
|-------|------|-------|
| width, height | int | > 0 |
| colourFormat | enum {Rgb24, Rgba32, Gray8, Binary1, …} | Must map to a format defined by the authoritative PXR spec (DEP-001) |
| pixelOrder | enum {RowMajorTopLeft, …} | Explicit; never implied |
| stride | int | ≥ width × bytesPerPixel |
| buffer | pooled bytes | Rented from a pool; returned on dispose; never converted to hex in the real-time path |
| pxrSpecVersion | string | Version of the PXR spec this matrix conforms to |
| provenance | ref → PxrMatrix? + TransformDescriptor | Set for derived matrices (gray, mask, normalized); null for source matrices (FR-005) |

**Invariants**: A source matrix is immutable after creation. Derived matrices never overwrite
their source. A round trip through `IPxrCodec` yields byte-equal pixels (FR-002).

### PixelRegion (Region of Interest) — *Transient-frame*
`parent: ref PxrMatrix`, `bounds: IntRect` (must lie within the parent), `mask: PxrMatrix?`
(Binary1, same size as bounds). It is a view (no copy) unless explicitly materialized.

### CapturedFrame — *Transient-frame* — `AirLearning.Capture`
| Field | Type | Rules |
|-------|------|-------|
| sequence | long | Strictly increasing per camera session; gaps = dropped frames (counted) |
| captureTimestamp | monotonic µs | From the acquiring node's clock; companion → TV clock offset tracked per session |
| cameraRef | ref CameraDevice | |
| negotiatedMode | ref CaptureMode | Actual, not requested |
| orientation, mirrored | enum, bool | Sensor-level, before display transform |
| pixels | PxrMatrix | Source matrix |

### CameraDevice — *Session*
`id` (provider-scoped, not a person), `category` {UsbWebcam, Uvc, SamsungExternal, Integrated,
Dslr, Mirrorless, Network}, `capturePath` {Direct, CompanionUvc, CompanionHdmiUvc,
CompanionNetwork}, `displayName`, `status` {Available, InUse, Disconnected, Unauthorized}.

### CameraCapabilities — *Session*
`modes: CaptureMode[]`, where each CaptureMode is `{width, height, fps, pixelFormat}`.
`controls` covers mirror, rotation and exposure where supported. `requiredPrivileges: string[]`.

### DeviceCapabilityProfile — *Persistent (docs + settings; no child data)*
`tvModel`, `firmware`, `tizenVersion`, `dotnetRuntime`, `cpuArch`, `cameraModel`, `capturePath`,
`verifiedCapabilities: {capability → Verified|Failed|Untested + evidenceRef}`, `limitations`.
It mirrors `docs/capability-matrix.md` (FR-014).

---

## 2. Observation

### HandObservation (Hand Landmarks) — *Transient-frame*
`frameSequence`, `timestamp`, `landmarks: Point3[21]` (normalized image coords; z relative),
`handedness` {Left, Right, Unknown} with confidence, `detectionConfidence`, `trackId` (session-local
integer, **not** a biometric identity).

### FingertipObservation — *Transient-attempt*
| Field | Type | Rules |
|-------|------|-------|
| frameSequence, timestamp | long, µs | Must reference a real CapturedFrame (FR-100) |
| position | Point2 in **NormalizedTracking** space | 0..1 range; outside = off-frame |
| confidence | float 0..1 | Below `trackingConfidenceMin` → treated as lost |
| trackId | int | Must equal the session's `activeLearnerTrackId` to feed a stroke |
| penSignal | enum {Down, Up, Unknown} + source {Pinch, Dwell, Remote} | From `IPenStateSource` |

### ActiveLearnerSelection — *Session*
`trackId`, `selectedBy` {Parent, AutoSingleHand}, `lockedAt`, `writingRegion: Rect` (calibrated,
in NormalizedTracking space). On ambiguity, the selection is suspended, never silently transferred
(edge case "child and parent overlap").

---

## 3. Writing

### TrajectoryPoint — *Transient-attempt*
`position` (WritingCanvas space), `timestamp`, `confidence`, `drawing: bool`,
`discontinuityBefore: bool`, `provenance` {Raw, Filtered}, `sourceFrameSequence`.

### WritingStroke — *Transient-attempt*
| Field | Type | Rules |
|-------|------|-------|
| index | int | Order within the attempt |
| rawPoints, filteredPoints | TrajectoryPoint[] | Both retained during active recognition (FR-037) |
| start, end | timestamp | |
| segments | int[] | Split indices at tracking discontinuities; **no interpolation across a discontinuity** (FR-032) |
| derived | {length, duration, meanSpeed, directionHistogram, bbox, closed: bool, selfIntersections} | Computed, not authored |

### StrokeCollection / Attempt — *Transient-attempt*
`attemptId`, `mode`, `script`, `strokes: WritingStroke[]`, `undoStack`, `status`, `canvas:
CharacterCanvas?`, `result: RecognitionResult?`, `generation: int`.

`generation` increments on undo, clear and cancel. Any recognition result whose generation is
older than the current one is discarded (stale-result invariant, FR-033).

### CharacterCanvas — *Transient-attempt* — `AirLearning.Writing`
`pxr: PxrMatrix` (Binary1 or Gray8), `size` (default 64×64, configurable), `normalization:
{scale, offset, aspectPreserved: true, strokeThickness}`, `strokeRefs`, `componentMasks:
PxrMatrix[]` (per connected component). Rasterized from **filtered strokes only**, never from a
template.

---

## 4. Recognition

### RecognitionCandidate
`symbolId` (ref ScriptSymbol), `score: float`, `evidence: {strokeScore, rasterScore,
structuralRuleHits[]}`, `recognizerVersion`.

### RecognitionResult — *Transient-attempt*
| Field | Type | Rules |
|-------|------|-------|
| outcome | enum {Accepted, Uncertain, Unknown, Incomplete, OutOfRange} | Never forced to Accepted (FR-044) |
| candidates | RecognitionCandidate[] | Ranked, ≥ 0 |
| accepted | RecognizedCharacter? / RecognizedNumber? | Only when outcome = Accepted |
| thresholds | {acceptMin, marginMin} | From the active RecognitionProfile |
| attemptGeneration | int | Must equal the attempt's current generation to be delivered |

### RecognitionProfile — *Package* (per script pack, overridable by `recognitionTolerance`)
`weights` {pointCloud, raster, structural}, `acceptMin`, `marginMin`,
`orientationToleranceDeg` (default ±15°: the recognizer also evaluates rotations of the
canvas/point cloud within this range and keeps the best score; rotations beyond it are not
normalized away, so orientation remains distinguishing evidence, FR-041), `incompleteRules`.

**Invariant**: The recognizer API has **no parameter for the expected lesson answer**. Guided
modes compare the result to the target *after* recognition (FR-045).

### RecognizedCharacter
`languageId`, `scriptId`, `symbolId`, `unicode: string` (may be multiple code points, FR-047),
`graphemeRef`, `glyphRef` (font glyph used for the canonical display; distinct from the drawing).

### RecognizedNumber
`script` {Latn, Deva, Mixed}, `digitSymbols: symbolId[]` (ordered), `text: string` (as written,
e.g. "१५"), `value: int?` (null if not established), `status` {Accepted, OutOfRange, Uncertain}.
Rules: `value` is computed only from digit identities; it is never clamped. Mixed scripts give
`Uncertain` (R6, DEP-010).

---

## 5. Scripts, languages and content

### ScriptDefinition — *Package*
`scriptId` (ISO 15924, e.g. Latn, Deva), `direction` {LTR, RTL, TTB}, `symbols: ScriptSymbol[]`,
`compositionRules` (script-pack specific, e.g. Devanagari consonant+matra, conjuncts),
`recognitionProfileRef`, `fontRequirements`.

### ScriptSymbol
`symbolId` (stable, e.g. `deva.ka`, `latn.A`, `deva.digit.5`), `unicode`, `kind` {Letter,
Consonant, IndependentVowel, DependentVowelSign, Conjunct, Sign, Digit, Combination},
`components: symbolId[]` (for combinations), `numericValue: int?`, `templatesRef`.

### LanguageDefinition — *Package*
`languageId` (BCP 47, e.g. `en`, `hi`), `locales` (e.g. `en-IN`, `hi-IN`), `scripts: scriptId[]`,
`numberNamingRef`.

### LanguagePack — *Package*
`packId`, `version` (semver), `languageId`, `scripts`, `contentPackageRef`, `assetManifest`
(path, sha256, license, owner), `validationState` {Unvalidated, Valid, Invalid + diagnostics}.
Activation is allowed only when Valid **and** `review.status = approved` (FR-075, FR-076, §4.7). A
Valid draft is reported as "Valid — not activatable (draft)".

### EducationalAssociation — *Package*
`symbolId | numericValue`, `locale`, `kind` {Name, Sound, ExampleWord, Phrase, Counting},
`text`, `speechRef`, `animationRef`, `objectRef`, `difficulty`, `reviewedBy`, `reviewedAt`.
Multiple associations per symbol are allowed; one is selected at feedback time (FR-074).

### SpeechDefinition — *Package*
`speechId`, `locale`, `text`, `audioAsset?` (primary), `ttsAllowed: bool`, `voiceHint`,
`validatedBy`.

### AnimationDefinition — *Package*
`animationId`, `kind` {ObjectEntrance, Counting, PlaceValue, LetterAnimate, StrokeDemo, Reinforcement},
`asset?`, `parameters` {count, colour, size, orientation, motion, timing, position},
`reducedMotionVariant`. Rule: for kind = Counting, the rendered object count must equal
`parameters.count`, which must equal the recognized value (FR-063).

Schema: [contracts/content-package.schema.json](./contracts/content-package.schema.json).

### ScenePlacement — *Transient-attempt* — `AirLearning.Education`
`objectId`, `bounds: RectF` (in the NuiDisplay space), `group: int` (e.g. the tens group for place
value). It is produced by the platform-free `CountingSceneBuilder`. For a Counting scene, the
number of placements equals the recognized value (FR-063).

---

## 6. Session and settings

### LearningSession — *Session*
`sessionId`, `state` (see §7), `mode: LearningModeId` (enum in `AirLearning.Core`) {FreeWriting, Guided, Alphabet, Number,
Tracing, ParentAssisted}, `languageId`, `previewMode` {Mirrored, NonMirrored, FullScreen, Overlay,
CanvasOnly, Split}, `activeLearner`, `currentAttempt`, `exerciseTarget?` (guided/tracing only),
`cameraAuthorized: bool`, `captureActive: bool`, `previewVisible: bool`.

Invariant: `previewVisible=false` does **not** imply `captureActive=false` (FR-019). The camera
indicator reflects `captureActive`.

### ParentConfiguration — *Persistent-settings*
`language`, `mode: LearningModeId`, `difficulty`, `cameraId`, `penMechanism` {Pinch, Dwell, Remote},
`writingRegion`, `gestureSensitivity`, `recognitionTolerance`, `speechVolume`, `speechRate`,
`sessionDurationMin`, `animationPrefs` {reducedMotion, highContrast}, `privacy`
{diagnosticsOptIn=false}, `pairedCompanion` {fingerprint, name, companionId}, `remoteHoldMs`
(default 250, range 150–600).
No child name, image or biometric fields exist. The companion **pairing secret is not part of
ParentConfiguration**: it lives in protected storage behind `ISecretStore` (research.md R10).
`ISettingsStore` and `ISecretStore` are both required from US1 onward.

### DiagnosticsSnapshot — *Session; aggregate only*
Counters and histograms: fps, dropped frames, latency percentiles per stage, recognition
outcome counts, memory trend, errors. It **contains no coordinates, frames or images**
(FR-089/097).

---

## 7. State transitions

### Air-writing session state machine (spec §Processing contracts)

```text
Uninitialized ──start(authorized)──▶ CameraInitializing ──ok──▶ CameraReady
CameraInitializing ──fail──▶ RecoverableError
CameraReady ──▶ WaitingForLearner ──learner selected──▶ LearnerCalibration ──region ok──▶ WaitingForPen
WaitingForPen ──hand tracked──▶ TrackingFingertip
TrackingFingertip ──pen Down──▶ StrokeInProgress
StrokeInProgress ──pen Up──▶ StrokeCompleted ──▶ WaitingForAdditionalStrokes
StrokeInProgress ──tracking lost / learner ambiguous──▶ StrokeSuspended
StrokeSuspended ──valid re-association + pen Down──▶ StrokeInProgress (new segment, no bridge)
StrokeSuspended ──timeout──▶ WaitingForAdditionalStrokes
WaitingForAdditionalStrokes ──pen Down──▶ StrokeInProgress
WaitingForAdditionalStrokes ──completion timeout | remote Play/Pause "done"──▶ CompletionEvaluation
CompletionEvaluation ──mode=Number──▶ NumberRecognition
CompletionEvaluation ──otherwise──▶ CharacterRecognition
CompletionEvaluation ──incomplete per rules──▶ WaitingForAdditionalStrokes
*Recognition ──Accepted──▶ RecognitionSuccessful ──▶ EducationalFeedback ──done──▶ WaitingForNextInteraction
*Recognition ──Uncertain|Unknown|Incomplete|OutOfRange──▶ RecognitionUncertain ──▶ WaitingForNextInteraction
WaitingForNextInteraction ──pen Down──▶ (new attempt) StrokeInProgress
any active ──undo / clear / cancel──▶ (generation++) WaitingForAdditionalStrokes | WaitingForPen
any ──pause──▶ Paused ──resume──▶ previous stable state
any ──camera lost / companion auth lost──▶ RecoverableError ──recovered──▶ CameraReady
any ──end / camera stop──▶ SessionTerminated (capture stopped, buffers released)
```

Rules:
- Recognition is entered only from `CompletionEvaluation`, never per frame (FR-033).
- Entering `SessionTerminated` or a camera stop releases all Transient-frame and
  Transient-attempt data (FR-089).
- Mode, language, camera or learner changes during an attempt cancel it (generation++).

### Content package validation

```text
Unvalidated ──validate──▶ Valid ──activate (review.status = approved only)──▶ Active
Unvalidated ──validate──▶ Invalid(diagnostics)   (cannot be activated)
Valid (review.status = draft) ──activate──▶ refused ("not activatable: draft"); previous Active stays
Active ──newer Valid + approved package activated──▶ Superseded
```

### Companion connection

```text
Unpaired ──commit/reveal + SAS confirmed on both devices──▶ Paired(fingerprint pinned, secret stored)
Pairing ──SAS mismatch / timeout / bad reveal──▶ Unpaired (3 aborts → 5-min lockout)
Paired ──connect + token──▶ Connected ──stream──▶ Streaming
Streaming ──auth failure / fingerprint mismatch──▶ Rejected (no fallback)
Streaming ──network loss──▶ Disconnected ──reconnect (same pin)──▶ Connected
```

---

## 8. Coordinate spaces (§3.3)

| Space | Origin / units | Produced by |
|-------|----------------|-------------|
| CameraSensor | sensor pixels | camera |
| DecodedFrame | frame pixels, top-left | decoder (after orientation fix) |
| PxrPixel | PXR matrix indices | PXR conversion (identity with DecodedFrame unless cropped) |
| NormalizedTracking | 0..1 × 0..1 of the decoded frame, **un-mirrored** | tracking |
| WritingCanvas | calibrated writing region, 0..1, **writer's perspective** (mirror applied so letters are not reversed) | calibration transform |
| NuiDisplay | screen pixels (1920×1080) | `DisplayTransform` (crop, scale, letterbox, mirror) |

One `DisplayTransform` instance is shared by the video view and the trail view (FR-021).
Recognition uses WritingCanvas, so preview mirroring never changes the recognized identity.
Details belong in `docs/coordinate-systems.md`.
