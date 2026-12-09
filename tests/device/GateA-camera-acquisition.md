# Gate A — Camera acquisition (V1, V2, V3) — T060

**Status**: protocol written. Execution is BLOCKED(DEP-002) until it runs on the declared TV and its
results are recorded in `docs/capability-matrix.md`.

## Equipment record (fill in)

| Item | Value |
|------|-------|
| TV model / firmware / Tizen version | |
| Companion hardware / OS | |
| Webcam model (USB / UVC) | |
| DSLR / mirrorless model, lens, HDMI output mode | |
| HDMI-to-USB (UVC) capture adapter model | |
| Network (Wi-Fi 5 GHz / Ethernet) | |

## V1 — Direct TV camera probe

1. Build the direct variant (`dotnet build src/AirLearning.Tv -c Release -p:EnableDirectCamera=true` plus the
   certificate properties) and install it with `sdb install`.
   - If installation is refused because of the camera privilege, **record the exact error**. That
     is the V1 result (partner-level privilege required, research.md R2).
2. Plug the webcam into the TV's USB port. Launch the app → **Allow camera** → **Use a camera
   plugged into this TV**.
3. Expected (any of these is a valid, recorded outcome):
   - The cameras are listed, a camera is chosen, and a live preview appears → record the modes and FPS.
   - "This TV does not allow the app to use the camera…" (privilege refused) → record it.
   - "No camera was found…" → record it, including whether the TV's own camera app sees the webcam.
4. Evidence: a photo of the TV screen, plus the `sdb dlog -v | grep -i camera` excerpt.

## V2 — Companion + webcam

1. Plug the webcam into the companion PC. Run `AirLearning.Companion --list-cameras`; record the
   listed modes.
2. Start `AirLearning.Companion`. Note its IP address and port ("Enter on TV").
3. On the TV: **Allow camera** → **Pair a camera device** → enter the IP address → compare the 6
   digits on both screens → confirm on both (**Numbers match** on TV, `y` on the companion).
4. **Use camera device at …** → choose the webcam (the default choice is ≤720p, highest FPS).
5. Expected:
   - live preview of the room; the info line shows ≥ 1280×720 and ≈30 fps;
   - "● Camera on" is visible;
   - moving a hand in front of the camera is visible with no obvious freeze.
6. Stop checks:
   - Blue (or **Stop camera**) → the companion console prints "Capture stopped" within 0.5 s; the
     webcam LED turns off; the TV shows "○ Camera off".
   - Red hides the preview → the indicator still shows "Camera on (preview hidden)".
   - Press Home on the remote during preview → the companion prints "Capture stopped" (the app
     paused, so capture stopped).
7. Security checks (record each):
   - A second TV/PC trying to connect at the same time gets HTTP 401.
   - Run `AirLearning.Companion --unpair-all`, then try to connect from the TV → the TV says it
     could not connect (401). Re-pair to continue.
   - During pairing, choose **Numbers differ** → pairing is cancelled with the interception
     warning, and nothing is stored.
8. Evidence: photos; the companion console log; `Stats` FPS and dropped counts.

## V3 — Companion + DSLR / mirrorless via HDMI-UVC adapter

1. Camera settings:
   - clean HDMI output (no overlays/OSD);
   - auto power-off disabled;
   - movie/live-view mode;
   - HDMI resolution 1080p if possible.
2. Connect camera HDMI → capture adapter → companion USB. Run `--list-cameras` and note the
   adapter's index.
3. Create `capture-adapters.json` in the companion config directory, for example:
   ```json
   [ { "index": 1, "name": "Elgato Cam Link 4K", "category": "Dslr", "cameraModel": "Canon EOS 250D" } ]
   ```
4. Restart the companion → on the TV the camera is listed as "<model> via <adapter> (Dslr via HDMI
   capture)". Select it.
5. Expected: live preview as in V2.
6. Record: camera model, adapter, negotiated mode, FPS, and the **added latency**. Measure it by
   filming a stopwatch on a phone and photographing the TV and the phone together: the difference
   between the two readings is the latency.
7. Negative check: a DSLR plugged into the companion **directly by USB** (no adapter, no webcam
   mode) must **not** appear as a webcam. Record what is listed.

## Pass criteria (Gate A)

- V2 and V3 both pass on the declared hardware, and V1 has a recorded result (success or refusal).
- All stop, hide and security checks behave as described.
