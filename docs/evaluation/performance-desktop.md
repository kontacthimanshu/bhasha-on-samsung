# Desktop micro-benchmarks (T178 / T200)

**Engineering signal only.** Measured on the x64 development PC (BenchmarkDotNet ShortRun, in-process) on 2026-12-09.
TV timings come only from Gate I (`tests/device/GateI-performance.md`).

Run: `dotnet run -c Release --project tests/AirLearning.Benchmarks -- --filter *` (append `--quick` for a short run).

| Benchmark | Before T200 | After T200 | Allocated / op |
|-----------|-------------|------------|----------------|
| FramePreprocessor letterbox 1280×720 → 192² (palm input) | 588 µs | **252 µs** | 0 B |
| FramePreprocessor rotated crop → 224² (landmark input) | 1,346 µs | **558 µs** | 0 B |
| PalmDecoder.Decode (2016 anchors) | 32 µs | 32 µs | 2.5 KB (only on detection frames) |
| PxrMatrix allocate + fill 1280×720 RGB | 200 µs | — | 88 B |
| CharacterRasterizer 64² canvas | 68 µs | — | 24 KB (per attempt) |
| PointCloudRecognizer ($P, 87 templates) | 7.7 ms | — | 160 KB (per attempt) |
| RasterKnnRecognizer (87 templates) | 46 µs | — | 48 KB (per attempt) |
| FusionRecognizer end-to-end (English) | 9.9 ms | — | 843 KB (per attempt) |

## T200 changes
- `FramePreprocessor.WarpToTensor` now fetches each source row once per pixel; before, it made 12 `GetRow` calls through a closure. That makes the per-frame warp 2.3–2.4× faster with zero allocation. `WarpEquivalenceTests` proves the output is bit-identical to the reference implementation, including at borders.
- Already allocation-free per frame:
  - HandTracker tensors (preallocated);
  - RasterTrailView (`TrailRasterizer` reuses its buffer);
  - the preview upload (decoded by the platform JPEG decoder; only the newest frame is decoded).
- Recognition runs once per attempt, not per frame. At about 10 ms on desktop it is well inside the NFR-003 budget, so it was left unchanged. Re-measure on the TV CPU at Gate I.
