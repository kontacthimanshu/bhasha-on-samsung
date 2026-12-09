# Gate I — Performance and fault recovery on hardware (V16–V17)

**Status**: protocol written. Execution is BLOCKED until the TV is available (DEP-002). Sample sizes follow DEP-009, or the defaults below when it is unset.
**Desktop reference** (relative regression signal only): `dotnet run -c Release --project tests/AirLearning.Benchmarks -- --filter *`.

## V16 — 60-minute soak
1. Use the companion path with a 720p webcam at 30 fps. Use the Writing screen in Free Writing mode. Open the Info key (diagnostics) once at the start.
2. A tester writes continuously for 60 minutes: letters, numbers, Hindi. They pause 2 minutes every 15 minutes.
3. Every 5 minutes, record from diagnostics:
   - fps;
   - dropped frames;
   - p50/p95 of `capture-to-trail` and of recognition;
   - managed memory.
   Also record RSS via `sdb shell "cat /proc/$(pidof org.pxrair.airlearning)/status | grep VmRSS"`.
4. **NFR-007 acceptance**:
   - Ignore the first 10 minutes (warm-up).
   - Fit a linear trend to managed heap and to RSS.
   - The slope must be ≤ 5 MB/hour for both.
5. Latency targets (NFR-001–003): `capture-to-trail` p95 meets the spec target, and recognition p95 meets the spec target. Record the measured values.

## V17 — Fault injection (repeat each ≥ 5 times)
| Fault | Expected |
|-------|----------|
| Unplug the webcam mid-stroke | The trail stops with no bridge line. The recovery dialog ("The camera stopped") appears; Try again reconnects. |
| Kill the companion app or Wi-Fi mid-session | Recovery dialog ("The camera helper went away") within 5 s. Try again reconnects to the same pinned companion. |
| Start an impostor companion on the same IP | Connection refused (fingerprint mismatch) and no video. |
| Press Home mid-feedback | The camera stops (webcam LED off). On return: camera setup, with no silent restart. |
| CPU overload (companion at 1080p 60 fps) | The drop counter rises and the UI stays responsive. No fabricated trail points. |

## Record
| Item | Result | Evidence |
|------|--------|----------|
| Heap slope (MB/h) | | CSV + fit |
| RSS slope (MB/h) | | CSV + fit |
| capture-to-trail p50/p95 (ms) | | |
| Recognition p50/p95 (ms) | | |
| Fault table (5× each) | | video |

Copy the results to `docs/evaluation/gate-i-performance.md`.
