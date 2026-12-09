# Gate C — Tizen.NUI live rendering (V5) — T061

**Status**: protocol written. Execution is BLOCKED(DEP-002) until it runs on the declared TV.

## Setup

- Developer mode is on, the TV is connected with `sdb connect <TV-IP>`, and the `.tpk` is signed
  with your Samsung certificate profile (see the root README "Testing on a Samsung TV").
- The companion is running, the webcam is attached and the companion is paired (Gate A V2).

## Steps and expected results

| # | Step | Expected / record |
|---|------|-------------------|
| 1 | `sdb install org.pxrair.airlearning-1.0.0.tpk`, then launch from Apps | Installs; the consent screen appears within 3 s |
| 2 | Look at the consent text from 3 m away | Readable; the Allow button is clearly focused (yellow and enlarged) |
| 3 | Allow → Use camera device → choose the webcam | Live preview fills the screen (letterboxed if the aspect differs) |
| 4 | Green (or **Mirror**) toggles mirroring | Raising your right hand: in mirrored mode the image moves like a mirror. Non-mirrored is the reverse. The preview is never stretched |
| 5 | Red toggles preview | The preview hides and shows; the indicator keeps "Camera on" |
| 6 | Blue | Capture stops immediately and the indicator shows "Camera off" |
| 7 | Record remote keys | On the writing screen (from US2 on) and here, note which keys arrive: OK short and **held ≥ 250 ms**, Back, arrows, **Play/Pause**, Red, Green, Yellow, Blue, Menu. Use `sdb dlog \| grep -i key` if unsure. Missing keys mean the on-screen buttons are used instead |
| 8 | Settings → Diagnostics (from US11) or `sdb dlog` | Record the secret-store backend: `secure-repository` or `app-private-encrypted` (R10) |
| 9 | Run the preview for 10 minutes | No freeze; FPS in the info line stays ≥ 25; record the dropped-frame count |
| 10 | Press Home, then reopen the app | The camera was stopped on Home; reopening asks for consent again |

## Pass criteria (Gate C)

- Steps 1–6, 9 and 10 pass.
- Step 7 (key availability) and step 8 (secret backend) are recorded in `docs/capability-matrix.md`.
