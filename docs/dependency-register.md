# Dependency Register (constitution §3.1)

Every third-party package, model, font, platform API and content asset is evaluated before use.
Columns: Tizen/CPU compatibility · runtime · memory · license · redistribution · offline use ·
security · maintenance.

| Dependency | Version | Used by | Tizen / CPU compatibility | Runtime | Memory | License | Redistribution | Offline | Security | Maintenance |
|------------|---------|---------|---------------------------|---------|--------|---------|----------------|---------|----------|-------------|
| Tizen.NET.Sdk (MSBuild SDK) | 1.2.1 | TV build/packaging | Builds `tizenNN` apps; .tpk signing | Build only | n/a | Apache-2.0 | n/a (build tool) | Yes (cached) | Signs with Samsung cert supplied by owner | Samsung, active |
| TizenFX (Tizen.NET / API8+) | 11.0.0.x refs, API set per TFM | TV app (NUI, Multimedia, Preference, ML, TTS, SecureRepository) | Platform API on Tizen TV; availability per TV verified at Gate C | Device runtime | Platform | Apache-2.0 | Part of platform | Yes | Privileges declared in manifest | Samsung, active |
| Tizen.Security.SecureRepository | platform | Pairing-secret storage (T050) | TV profile availability **unverified** → fallback to encrypted app-private file | Device | Negligible | Apache-2.0 | Platform | Yes | Preferred secret store | Platform |
| Tizen.MachineLearning.Inference (SingleShot) | platform | Direct-path hand tracking (T071) | NNStreamer TFLite on TV **unverified** (Gate D) | Device CPU/NPU | Model-dependent | Apache-2.0 | Platform | Yes | Model hash verified on load | Platform |
| Tizen.Uix.Tts | platform | Optional TTS (T143) | Voices en/hi per TV **unverified** (Gate H) | Device | Platform | Apache-2.0 | Platform | Yes | No network | Platform |
| System.Threading.Channels | 6.0.0 | netstandard2.1 frame queue. Must match the TV's in-box .NET 6 assembly (TizenRuntimeAssemblyTests) | Pure managed | Any | Small | MIT | Yes | Yes | Low risk | Microsoft, active |
| System.Text.Json | 6.0.11 | netstandard2.1 / TV protocol and content. Must match the TV's in-box .NET 6 assembly: 9.0 failed to load on the Tizen 8.0 TV (2026-12-09). 6.0.11 includes the CVE-2024-43485 fix; on the TV the runtime's own copy is used | Pure managed | Any | Small | MIT | Yes | Yes | Low risk | Microsoft, active |
| Microsoft.ML.OnnxRuntime | 1.20.1 | Companion hand tracking (CPU) | Companion only (win-x64/linux-x64); not on TV | .NET 8 | ~30–60 MB native | MIT | Yes | Yes | Native code; pinned version | Microsoft, active |
| OpenCvSharp4 (+runtime.win / linux-x64) | 4.10.0.20241108 / 4.10.0.20240717 | Companion UVC capture, JPEG encode | Companion only | .NET 8 | ~60 MB native | Apache-2.0 (OpenCV Apache-2.0) | Yes | Yes | Native code; pinned | Community (shimat), active |
| JsonSchema.Net | 7.3.4 (net8.0) / 5.5.1 (netstandard2.1 + TV) | Content validation in AirLearning.Education (TV, tools, tests) against the linked contract schema. 5.x is the last line compatible with System.Text.Json 6 | Pure managed | net8.0, netstandard2.0 (TV) | Small | MIT | Yes | Yes | Low risk | Community (json-everything), active |
| xunit / xunit.runner.visualstudio / Microsoft.NET.Test.Sdk | 2.9.3 / 2.8.2 / 17.12.0 | Tests only | Dev machine | net8.0 | n/a | Apache-2.0 / MIT | Not shipped | Yes | Test-only | Active |
| FsCheck.Xunit | 3.1.0 | Property tests only | Dev machine | net8.0 | n/a | BSD-3-Clause | Not shipped | Yes | Test-only | Active |
| NetArchTest.Rules | 1.3.2 | Architecture tests only | Dev machine | net8.0 | n/a | MIT | Not shipped | Yes | Test-only | Maintained |
| BenchmarkDotNet | 0.14.0 | Benchmarks only | Dev machine | net8.0 | n/a | MIT | Not shipped | Yes | Test-only | Active |
| MediaPipe palm detection + hand landmark models (ONNX via OpenCV Zoo 2023feb; TFLite full) | sha256 in `models/models.json` / `models.tflite.json` | Hand tracking (T069) | ONNX on companion (verified locally); TFLite on TV **unverified** (Gate D) | ONNX Runtime / Tizen ML | 4–5.5 MB each | Apache-2.0 | Yes (files in repo) | Yes | Hash and tensor specs checked on every load; cards in `models/MODEL_CARDS.md` | Google MediaPipe / OpenCV Zoo, active |
| Noto Sans Devanagari (variable TTF) | google/fonts main, sha256 14ec4af41f27482216d1c2229f417ff9b1425e1babb014e57d1d40d03229853e | Devanagari rendering on TV (T122) | NUI `FontClient.AddCustomFontDirectory`; complex-script shaping by the platform text engine (Gate F visual check) | TV | 0.64 MB | SIL OFL 1.1 (`src/AirLearning.Tv/res/fonts/OFL-NotoSansDevanagari.txt`) | Yes | Yes | Font only; no code | Noto project, active |
| ASP.NET Core shared framework (Kestrel, WebSockets) | .NET 8 (`Microsoft.NET.Sdk.Web`) | Companion TLS WebSocket server (T044) | Companion only (win-x64 / linux-x64) | .NET 8 | ~20 MB | MIT | Part of the .NET runtime | Yes | Binds LAN addresses only; TLS with pinned self-signed cert; see `docs/security-review.md` | Microsoft, active |
| Microsoft.ML.OnnxRuntime.Managed | 1.20.1 (transitive) | Companion | Companion only | .NET 8 | Small | MIT | Yes | Yes | Pinned with OnnxRuntime | Microsoft, active |
| Json.More.Net / JsonPointer.Net / Humanizer.Core / JetBrains.Annotations | net8.0: 2.1.1 / 5.3.1 / 2.14.1; TV: 1.9.0 / 3.0.3 / – / 2021.2.0 (transitive via JsonSchema.Net) | Content validation (TV + tools) | Pure managed, netstandard2.0 | Any | Small | MIT / MIT / MIT | Yes | Yes | Low risk | Community, active |
| Microsoft.Bcl.AsyncInterfaces, System.Text.Encodings.Web, System.Runtime.CompilerServices.Unsafe | 6.0.x (transitive via System.Text.Json 6.0.11) | TV (netstandard) | Pure managed | Any | Small | MIT | Yes | Yes | Low risk | Microsoft, active |
| System.Memory, System.Buffers, System.Numerics.Vectors, System.Runtime.CompilerServices.Unsafe, System.Threading.Tasks.Extensions, Microsoft.NETCore.Platforms | 4.5.5 / 4.5.1 / 4.4.0 / 6.0.0 / 4.5.4 / 3.1.0 (transitive) | TV (netstandard) and companion | Pure managed polyfills | Any | Small | MIT | Yes | Yes | Low risk | Microsoft |
| Tizen.NET.API8 | 8.0.0.15631 (transitive via Tizen.NET) | TV reference assemblies | API 8 surface; runtime availability per TV verified at Gate C | Build refs | n/a | Apache-2.0 | Platform | Yes | n/a | Samsung |
| Content assets (EN/HI/numbers packages, stroke demos, digit templates) | in repo (`content/`, `src/AirLearning.Recognition/Numbers/Templates`) | Education / Recognition | Data only | Any | < 2 MB | Project-owned; packages are DRAFT until reviewed (DEP-003/DEP-007) | Yes (project-owned) | Yes | sha256 per asset in package manifests | Project |

## Verification (T197)
Run `dotnet list AirLearning.sln package --include-transitive` (also per `src/AirLearning.Tv` and `src/AirLearning.Companion`). On 2026-12-09 every package it reported is listed above.
There are no recorded audio files yet: DEP-007. Their license rows are added when they arrive.
