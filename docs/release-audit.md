# Release audit (T204): PRELIMINARY

**Date**: 2026-12-09. **Verdict: NOT RELEASABLE yet.**
The software is implemented and passes its engineering tests. Release needs:
- the hardware gates A–I (DEP-002, plus DEP-001 for Gate B);
- reviewed content (DEP-003);
- recorded audio (DEP-007);
- real-writer evaluation data (DEP-008);
- legal review (DEP-011, `docs/privacy-assessment.md`).
Re-run this audit after those inputs exist. The owner signs at the end.

## §4.5 Prohibition of substitute implementations
| Prohibited substitute | Status | Evidence |
|-----------------------|--------|----------|
| Hardcoded recognized characters | Not present | `FusionRecognizer`; `NoLessonAnswerLeakTests` |
| Predetermined answers based on the lesson | Not present: `RecognitionInput` has no target field, and modes compare only after recognition | `NoLessonAnswerLeakTests`, `LearningModeTests` |
| Random classification | Not present: deterministic scoring; low confidence → Uncertain | Recognition tests |
| Mouse/touch-only writing | Not present: input is camera fingertip tracking only | `FingertipPipeline` |
| Static photos instead of live camera | Not present in production; `FakeCameraProvider` is test-only | `DependencyRulesTests` (no test doubles in production) |
| Generated fingertip coordinates instead of tracking | Production uses the MediaPipe models; `SyntheticTrajectoryBuilder` is TestKit-only | Architecture tests |
| Synthetic trails shown as the child's | Not present: the trail is drawn from observed points; demos and outlines are labelled and separate | `TracingOutlineView`, `ComparisonView` |
| Template glyphs without recognition | Not present: the glyph is shown only after a recognition result | `SessionOrchestrator` |
| PXR claimed without real pixel processing | Every frame/canvas is a `PxrMatrix`. **The PXR codec conformance against the existing PXR spec is pending DEP-001 (Gate B).** | `Pxr.Tests`; Gate B BLOCKED |
| Fake speech/animation completion | Completion comes from platform callbacks (`Player.PlaybackCompleted`, `TtsClient`, NUI animation `Finished`) | Tizen providers |
| Emulator-only camera validation | No emulator result is recorded as evidence | Capability matrix: all Untested |
| DSLR claimed without validation | Not claimed: declared as "via HDMI-UVC, Untested" | Capability matrix |

**Synthetic data use**: only in tests and in `docs/evaluation/*-latest.md`, where it is labelled SYNTHETIC. ✔

## Principles I–XXIV
| # | Principle | Engineering status | Release blocker |
|---|-----------|--------------------|-----------------|
| I | PXR-first | `PxrMatrix` everywhere; source and derived kept separate | Gate B (DEP-001 codec conformance) |
| II | Real camera, HW independence | `ICameraProvider`: direct Tizen camera + companion (UVC, HDMI-UVC) | Gate A on hardware |
| III | Tizen.NUI/.NET | NUI app, tizen80, domain netstandard2.1 | Gate C |
| IV | Capability verification | Capability matrix maintained; nothing claimed | All hardware rows Untested |
| V | Real-time video + trail | Preview, mirror, canvas-only, split, dimming; one `DisplayTransform` | Gate C/D latency |
| VI | Hand/finger tracking | MediaPipe palm + landmarks; active-learner lock; no skin thresholding | Gate D; tracking reliability (V20, DEP-008) |
| VII | Virtual pen | State machine; pinch/dwell/remote; undo/clear/cancel | V18 on TV |
| VIII | Temporal reconstruction | Raw → filtered → strokes → raster, all kept separate | — |
| IX | Algorithmic recognition | $P + raster kNN + structural rules; rejection; ranked candidates | Real-writer accuracy (T199, DEP-008) |
| X | Language independence | Packs + `LanguagePackRegistry`; RTL/vertical test packs pass | — |
| XI | English | A–Z, a–z; content DRAFT | DEP-003 review, Gate E |
| XII | Hindi/Devanagari | Compositional recognizer, matras/signs, Noto font | DEP-003 educator inventory, Gate F |
| XIII | Numbers 0–100 | Latn + Deva, segmentation, no clamping; all 101 values tested | Gate G |
| XIV | Speech | Recorded audio first, then TTS; no overlap | DEP-007 audio, Gate H |
| XV | Animation | Exact counts, grouping, reduced motion | Gate H |
| XVI | Knowledge as data | JSON packages + schema + validator; approval gate; supersession | DEP-003 |
| XVII | Child/parent experience | Supportive phrases; parent settings via Menu | V18 |
| XVIII | Learning modes | All six modes | V18 |
| XIX | Privacy/security | Consent gate, no persistence, LAN-only, pinned TLS; security review | DEP-011 legal; P1/P2 in the privacy assessment |
| XX | Performance | Benchmarks; zero-alloc warp; ≤ 5 MB/h heap slope in simulation | Gate I soak on TV |
| XXI | Modularity | Architecture tests (dependency direction, platform isolation) | — |
| XXII | Offline-first | No internet at runtime (`OfflineResourceTests`) | Gate I offline run |
| XXIII | Accessibility/inclusion | Contrast-tested palettes, large text, pen alternatives | V18 + V20 inclusion study |
| XXIV | Extensibility without regression | `ExtensionPackTests`, `ExtensibilityRulesTests`, `ContentUpdateTests` | — |

## Sign-off
| Role | Name | Date | Decision |
|------|------|------|----------|
| Owner | | | |
| Educator / language reviewer | | | |
| Privacy / legal | | | |
