# Bhasha: PXR Air Learning Engine

A native **Samsung Smart TV** app (Tizen.NUI, C#/.NET) where children **write letters and numbers in the air** with their index finger, in front of a camera.

On the TV, the app:
- draws the child's real trail live;
- recognizes what was written from PXR pixel data and stroke timing;
- answers with native-language speech and counting animations ("A for Apple", "क से कबूतर", five apples for 5).

It covers English A–Z and a–z, Hindi Devanagari (vowels, consonants, matras, signs) and the numbers 0–100 in both 0-9 and ०-९ numerals. It works **offline**. Video never leaves the home network and is never recorded.

## Architecture

```
 Webcam / DSLR (HDMI-UVC)                                Samsung TV (Tizen.NUI app)
 ┌──────────────────────┐   wss (pinned TLS, LAN)  ┌─────────────────────────────────────────────┐
 │ AirLearning.Companion │ ───────────────────────▶ │ Capture → Vision → Writing → Recognition →   │
 │ (PC: UVC capture,     │  preview JPEG + hand     │ Education (knowledge, speech, animation) →   │
 │  hand tracking)       │  landmarks               │ Tv (screens, trail, feedback)                │
 └──────────────────────┘                          └─────────────────────────────────────────────┘
        (or the TV's own camera API, "direct" build variant)
```

| Project | Role |
|---------|------|
| `Pxr.Core` / `Pxr.Codec` | PXR pixel matrices (canonical pixel representation) |
| `AirLearning.Core` | Primitives, session, settings, privacy lifetimes, accessibility palette |
| `AirLearning.Capture` | Camera abstraction, companion protocol, pairing and security |
| `AirLearning.Vision` | Palm and landmark models, fingertip pipeline, active-learner lock, pen state |
| `AirLearning.Writing` | Air-writing state machine, stroke reconstruction, PXR rasterization |
| `AirLearning.Recognition` | $P point cloud + raster kNN + structural fusion, numbers, `LanguagePackRegistry` |
| `AirLearning.Languages.English` / `.Hindi` | Script and language packs |
| `AirLearning.Education` | Content packages, validator, knowledge engine, feedback sequencing, six learning modes |
| `AirLearning.Tizen` / `AirLearning.Tv` | Platform adapters and the NUI app |
| `AirLearning.Companion` | PC companion (capture + tracking server) |
| `tools/` | ContentValidator, FixtureRecorder |

Specs and design live in `specs/001-pxr-air-learning/` (spec, plan, tasks, contracts, quickstart). Governance is in `.specify/memory/constitution.md`.

## Build and test (dev machine)

```powershell
dotnet build AirLearning.sln
dotnet test  AirLearning.sln
dotnet run --project tools/AirLearning.ContentValidator -- content/en content/hi content/numbers
dotnet run -c Release --project tests/AirLearning.Benchmarks -- --filter *
```

To test on a real Samsung TV, see [docs/tv-testing-guide.md](docs/tv-testing-guide.md). For the full validation, see [specs/001-pxr-air-learning/quickstart.md](specs/001-pxr-air-learning/quickstart.md) and the device protocols in [tests/device](tests/device).

## Status

| Gate | Scope | Automated (engineering) | On hardware |
|------|-------|-------------------------|-------------|
| A | Camera acquisition | ✅ | ⏳ needs TV (DEP-002) |
| B | PXR integration | ✅ | ⏳ needs PXR spec + vectors (DEP-001) |
| C | NUI live rendering | ✅ builds (tizen80) | ⏳ DEP-002 |
| D | Tracking + live trail | ✅ | ⏳ DEP-002 |
| E | English | ✅ (synthetic eval) | ⏳ DEP-002/008 |
| F | Hindi | ✅ (synthetic eval) | ⏳ DEP-002/003/008 |
| G | Numbers 0–100 | ✅ all 101 values × 2 scripts | ⏳ DEP-002/008 |
| H | Speech + animation | ✅ | ⏳ DEP-002/007 |
| I | Privacy, offline, performance, recovery | ✅ | ⏳ DEP-002 |

Content packages are **drafts** awaiting educator and native-speaker review. Release builds refuse to activate them; Debug builds show them as a labelled development preview.
Pre-release documents:
- [capability matrix](docs/capability-matrix.md)
- [release audit](docs/release-audit.md)
- [security review](docs/security-review.md)
- [privacy assessment](docs/privacy-assessment.md)
- [extending languages](docs/extending-languages.md)
