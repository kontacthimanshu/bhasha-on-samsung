# Contract: Library Extension Interfaces

**Feature**: [../spec.md](../spec.md) | **Data model**: [../data-model.md](../data-model.md)

These are the public, replaceable plug-in boundaries required by Principles II, VI, IX, X, XIV,
XV and XXIV. The signatures are **contract-level**: they fix responsibilities, inputs, outputs
and invariants. Exact C# names may change during implementation; the semantics may not.

Every interface has a **shared contract test suite** in `tests/` that each implementation must
pass (§4.3 "camera-provider contract tests", etc.).

---

## ICameraProvider — `AirLearning.Capture`

```csharp
interface ICameraProvider : IAsyncDisposable
{
    string ProviderId { get; }                          // e.g. "tizen-direct", "companion"
    IAsyncEnumerable<CameraDevice> DiscoverAsync(CancellationToken ct);
    Task<CameraCapabilities> GetCapabilitiesAsync(CameraDevice device, CancellationToken ct);
    Task<ICameraSession> OpenAsync(CameraDevice device, CaptureRequest request, CancellationToken ct);
    event EventHandler<CameraDeviceEvent> DeviceChanged; // Connected / Disconnected / Unauthorized
}

interface ICameraSession : IAsyncDisposable
{
    CaptureMode NegotiatedMode { get; }                 // actual, may differ from request
    ChannelReader<CapturedFrame> Frames { get; }        // bounded; DropOldest under overload
    CaptureStats Stats { get; }                         // delivered, dropped, fps
    Task StopAsync();                                   // stops acquisition immediately (FR-083/086)
}
```

**Invariants**:
- Frames come only from a physical device. `Fake*` providers exist only in test assemblies.
- `OpenAsync` fails with `CameraUnauthorized` if the parent has not authorized capture.
- After `StopAsync` or `DisposeAsync`, no further frames are produced and pooled buffers are
  returned.
- Disconnection completes the channel with `CameraDisconnectedException`; there is no silent
  reconnect to a different device.

---

## IInferenceRuntime — `AirLearning.Vision`

```csharp
interface IInferenceRuntime : IDisposable
{
    string RuntimeId { get; }                           // "tizen-ml-singleshot", "onnxruntime-cpu"
    IInferenceModel Load(ModelDescriptor model);        // path + sha256 + expected tensor specs
}
interface IInferenceModel : IDisposable
{
    void Run(ReadOnlySpan<TensorInput> inputs, Span<TensorOutput> outputs); // no per-call allocation
}
```

**Invariant**: A model whose sha256 or tensor specs differ from its descriptor is refused.
Runtime conformance: both runtimes must produce landmarks within ε on the recorded fixture set.

## IHandTracker / IPenStateSource — `AirLearning.Vision`

```csharp
interface IHandTracker
{
    HandTrackingResult Process(CapturedFrame frame);    // 0..n HandObservation, session-local trackIds
}
interface IPenStateSource                               // Pinch, Dwell, Remote implementations
{
    PenSignal Evaluate(HandObservation? hand, RemoteKeyState keys, TimeSpan now);
}
```

---

## IRecognizer — `AirLearning.Recognition`

```csharp
interface IRecognizer
{
    string RecognizerId { get; }
    RecognitionResult Recognize(RecognitionInput input, RecognitionProfile profile);
}
record RecognitionInput(
    CharacterCanvas Canvas,            // PXR raster evidence (FR-006)
    IReadOnlyList<WritingStroke> Strokes, // temporal evidence
    ScriptDefinition Script,
    int AttemptGeneration);
```

**Invariants**:
- **No parameter carries the expected lesson answer** (FR-045, §4.5).
- Output is deterministic for identical input, profile and recognizer version (deterministic
  recognizers).
- `Unknown`/`Uncertain` must be returned when thresholds are not met; never coerced.

`INumberAssembler` (number mode) consumes per-digit results plus stroke geometry and returns a
`RecognizedNumber` (value never clamped).

---

## IScriptPack / ILanguagePack — `AirLearning.Recognition`

```csharp
interface IScriptPack
{
    ScriptDefinition Definition { get; }
    IEnumerable<IRecognizer> AdditionalRecognizers { get; } // optional script-specific recognizers
    IStructuralRules? Rules { get; }                         // e.g. Devanagari composition
    string ComposeUnicode(IReadOnlyList<string> symbolIds);  // logical identity → Unicode sequence
}
interface ILanguagePack
{
    LanguageDefinition Definition { get; }
    IReadOnlyList<string> ScriptIds { get; }
    string ContentPackagePath { get; }
}
```

**Invariant**: Adding a pack requires no change to Capture, Pxr, Vision, Writing or the session
engine (FR-049). An isolated test pack (`tests/.../TestScriptRtl`) proves RTL plus a
multi-code-point grapheme flows through unchanged (US10).

---

## ISpeechProvider / IFeedbackSequencer — `AirLearning.Education`

```csharp
interface ISpeechProvider
{
    string ProviderId { get; }                          // "recorded", "tizen-tts"
    bool CanSpeak(SpeechDefinition speech);
    Task SpeakAsync(SpeechDefinition speech, SpeechOptions options, CancellationToken ct);
}
interface IFeedbackSequencer
{
    Task PlayAsync(FeedbackPlan plan, CancellationToken ct); // cancels/queues prior plan; no overlap
    Task ReplayAsync(CancellationToken ct);
}
```

**Invariant**: The sequencer reports completion only after the audio actually finishes playing
(no fake completion events, §4.5).

## IAnimationDirector — `AirLearning.Education` (implemented in `AirLearning.Tv`)

```csharp
interface IAnimationDirector
{
    Task PlayAsync(AnimationDefinition animation, AnimationParameters p, CancellationToken ct);
}
```

**Invariant**: For Counting animations, the number of rendered objects equals `p.Count`, and the
director reports the rendered count for verification (FR-063).

---

## ISettingsStore / ISecretStore — `AirLearning.Core` (implemented in `AirLearning.Tizen`)

```csharp
interface ISettingsStore
{
    ParentConfiguration Load();                         // defaults when nothing is stored
    void Save(ParentConfiguration configuration);       // never contains secrets or child data
}
interface ISecretStore
{
    string BackendId { get; }                           // "secure-repository" | "app-private-encrypted"
    bool TryGet(string key, out byte[] secret);
    void Set(string key, ReadOnlySpan<byte> secret);
    void Remove(string key);                            // e.g. on unpairing
}
```

**Invariants**:
- The companion pairing secret is stored only through `ISecretStore`.
- `ISettingsStore.Save` rejects any value identified as secret material.
- Neither store persists frames, trajectories or child-identifying data (FR-088).

---

## ILearningMode / SessionOrchestrator — `AirLearning.Education`

```csharp
interface ILearningMode
{
    LearningModeId Id { get; }                          // enum defined in AirLearning.Core (Session/LearningModeId.cs):
                                                        //   FreeWriting, Guided, Alphabet, Number, Tracing, ParentAssisted
    ScriptSymbol? CurrentTarget { get; }                // null in Free Writing
    FeedbackPlan Evaluate(RecognitionResult result, ILanguagePack language); // compares to target only AFTER recognition
    void Advance();                                     // next exercise
}
sealed class SessionOrchestrator                        // the single owner of the learning loop
{
    // AirWritingStateMachine.CompletionEvaluation → RecognitionCoordinator → ILearningMode.Evaluate
    //   → KnowledgeEngine → IFeedbackSequencer + IAnimationDirector; emits DiagnosticEvents.
    void SetMode(ILearningMode mode);                   // cancels the current attempt (generation++)
    void SetLanguage(ILanguagePack language);           // cancels the current attempt (generation++)
}
```

**Invariant**: A `RecognitionResult` whose `attemptGeneration` is stale never reaches
`ILearningMode` or feedback (FR-045, stale-result rule).

---

## ISceneRenderer — `AirLearning.Education` (implemented in `AirLearning.Tv`)

```csharp
record ScenePlacement(string ObjectId, RectF Bounds, int Group);
interface ISceneRenderer
{
    int Render(IReadOnlyList<ScenePlacement> scene, AnimationParameters p); // returns objects actually rendered
}
```

**Invariant**: `CountingSceneBuilder` (platform-free) produces exactly `value` placements. The
director renders through `ISceneRenderer` and reports its return value as the rendered count, so
the count can be verified without NUI (FR-063, §4.3).

---

## IPxrCodec — `Pxr.Codec`

```csharp
interface IPxrCodec
{
    string SpecVersion { get; }
    int Encode(PxrMatrix source, IBufferWriter<byte> destination, PxrEncodeOptions options);
    PxrMatrix Decode(ReadOnlySpan<byte> encoded);
}
```

**Invariants**:
- `Decode(Encode(m))` is pixel-equal to `m`.
- `Encode` is deterministic.
- Only compression modes defined by the authoritative spec are supported.

**The implementation is blocked on DEP-001.** No PXR syntax is defined in this repository until
the spec is supplied.
