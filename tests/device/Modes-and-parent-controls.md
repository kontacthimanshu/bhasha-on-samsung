# Modes and parent controls on the TV (quickstart V18)

**Status**: protocol written. Execution is BLOCKED until the TV is available (DEP-002). Record the results in `docs/capability-matrix.md`.

## Keys
- **Writing screen**: Right opens the mode tiles; Menu opens parent settings from any screen; Info opens diagnostics.
- **Writing actions**: Left = undo, Down = clear, Up = replay, Play/Pause = done, Yellow = pause/resume, Back = cancel.

## Steps
| # | Step | Expected |
|---|------|----------|
| 1 | Free writing: write A, then 7 | Feedback for each. There is no target text. |
| 2 | Guided: the target "Write: A" is shown; write B | "B for Ball", then "almost". The target stays A. |
| 3 | Guided: write A | "A for Apple", then "well done". The target moves to B. |
| 4 | Alphabet (English, then हिन्दी) | Letters in order: A, B, … and अ, आ, …. Devanagari is rendered correctly. |
| 5 | Numbers (English, then हिन्दी) | Starts at 0 or ०. Writing 15 or १५ is one attempt. |
| 6 | Tracing: the outline is grey and labelled "Trace"; follow it | The trail is drawn over the outline. Writing off the outline is recognized as written. |
| 7 | With a grown-up: the parent changes the target with the remote while their hand is in view | No strokes from the parent. The target changes. |
| 8 | Settings → Pen = Dwell; hold the finger still for the dwell time | The stroke starts and stops without a pinch. |
| 9 | Settings → Pen = Remote; hold OK for the remote-hold time | A stroke while OK is held. Short presses still act as OK. |
| 10 | Change the language mid-stroke | The stroke is discarded. The next attempt uses the new language. |
| 11 | High contrast on | Black background, white text, yellow focus. |
| 12 | Reduced motion on | Static counting layout with the same object count. |
| 13 | Session length 5 min | After 5 active minutes: "Time for a break!". The camera LED stays on (pause ≠ stop). |
| 14 | Stop camera now | The LED goes off. Returning requires camera setup. |
| 15 | Volume / speech speed | Audible change on the next feedback. |

Record: TV model, firmware, remote model, pass/fail per step, notes.
