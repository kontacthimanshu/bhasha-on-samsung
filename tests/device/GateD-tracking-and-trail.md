# Gate D — Hand tracking and live writing trail (V6, V7)

**Status**: protocol written; execution BLOCKED until a declared physical TV is available (DEP-002).
**Evidence rule (§4.5)**: only real learners, a real camera and a real Samsung TV count. Do not use recorded or synthetic input.

## Equipment

- A declared Samsung TV (record model code, firmware and Tizen version in `docs/capability-matrix.md`).
- A UVC webcam on the companion PC (companion path). For the direct path, use a TV build with `EnableDirectCamera=true`, if the camera privilege is granted.
- A 240 fps phone camera (slow motion) to measure latency. It films the learner's finger and the TV screen in one shot.
- Learners: at least 3 children aged 4–8, left- and right-handed, with consent from a guardian. Run at least 2 sessions with a parent also in view.

## V6 — Tracking

1. Start the companion, pair, start the camera, then choose **OK: Start writing**.
2. Calibration: every visible hand has a marker. Select the learner with Left/Right/OK and confirm the region.
   - PASS if markers follow each hand, the selected hand is highlighted, and the yellow region box follows arrow and Yellow/Blue presses.
3. Hold the writing hand still for 10 s. PASS if the red fingertip dot stays within about 15 px of the real tip.
4. Hide the hand behind the back for 2 s, then bring it back. PASS if the "Looking for the learner's hand…" label appears and writing resumes on return. No line may join the two positions.
5. A parent waves a hand in view while the child writes. PASS if the parent's hand never adds trail. If the hands overlap, the "Hands are overlapping" label appears.
6. Record the companion console's `Stats` fps and its tracking ms (from the companion log) for 60 s.

## V7 — Trail and latency

1. In **Mirror** view, draw a line, a curve and a disconnected two-stroke "T". PASS if the trail is on top of the fingertip in the video and the two strokes are not joined.
2. Press **Green** to cycle through Not mirrored, Board only and Split. Write "b" in each.
   - PASS if "b" never comes out as "d" on the board (writer's perspective).
   - PASS if on video the trail stays on the finger.
3. Latency: film finger and screen at 240 fps while drawing quick strokes. Count the frames from the finger moving to the trail moving, over 20 events. Report p50 and p95.
   - Target (NFR-004): p95 ≤ 150 ms companion and ≤ 120 ms direct. Compare with the app's `capture-to-trail` latency histogram, shown by the diagnostics screen (US11) once it exists.
4. Renderer: Tizen API 8 has no CanvasView, so only `RasterTrailView` exists (research R8). Measure UI fps while writing continuously for 60 s: count frames in the 240 fps video, or read the diagnostics screen once it exists. PASS if ≥ 30 fps. If the TV reports API ≥ 10, note it, because a CanvasView comparison then becomes possible.
5. Model equivalence: on the direct build, capture 10 landmark crops and their TFLite outputs. The export tool is not built yet; it is part of this gate's execution work. Save them to `tests/fixtures/landmark-references/`. Run `dotnet test tests/AirLearning.Vision.Tests`. PASS if `OnnxMatchesRecordedReferenceOutputs_WithinEpsilon` passes.

## Record

| Item | Result | Evidence file |
|------|--------|---------------|
| TV model / firmware / Tizen | | |
| Camera / mode | | |
| Tracking fps (companion) | | |
| p50 / p95 latency (slow-motion) | | |
| App histogram p95 | | |
| UI fps while writing | | |
| Occlusion: no bridging | | |
| Parent hand ignored | | |
| Model equivalence | | |
