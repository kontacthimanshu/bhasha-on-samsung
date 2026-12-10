# Testing on your Samsung Smart TV with a webcam

**Owner's TV**: QA75Q60CAKXXL. That is a 75" Q60C QLED, the 2023 model for India, which reports **Tizen 8.0** (`sdb capability`, 2026-12-09; it launched on 7.0 and was updated by firmware).

This is the hands-on guide for a first real-hardware run. The formal gate protocols are in `tests/device/`; record the results in `docs/capability-matrix.md`.

> **Where the webcam goes**: plug it into a **PC (the "companion")**, not into the TV.
> Samsung only lets third-party TV apps use a USB camera with partner-level privileges.
> The default build therefore receives video from the companion PC over your home network, encrypted and never recorded.
> A "direct camera" build exists (step 10), but expect it to be refused on a retail TV.

## 0. What you need
- The TV and a Windows 10/11 PC on the **same home network**. Ethernet or 5 GHz Wi-Fi is best. Don't use a guest network: guest networks block device-to-device traffic.
- A USB webcam, 720p at 30 fps or better, plugged into the PC.
- On the PC:
  - **.NET 8 SDK**;
  - **Tizen Studio**, or the Tizen extension for VS Code, with these packages installed through Package Manager:
    - *Samsung TV Extension*;
    - *Samsung Certificate Extension*.
  - Put `tizen-studio\tools` and `tizen-studio\tools\ide\bin` on your PATH, so that `sdb` and `tizen` work in a terminal.
- A Samsung account, needed for the certificate.

## 1. Note the TV details
On the TV, open **Settings → Support → About This TV**. Write down the model code and the software version, and add them to `docs/capability-matrix.md` (this is DEP-002).

The app targets TizenFX API 8 (Tizen platform 6.5), so it installs on 2022 and newer TVs, including this Q60C (Tizen 8.0).
After `sdb connect`, you can confirm the platform version with `sdb capability`, which prints a `platform_version` line.

## 2. Turn on Developer Mode on the TV
1. Open **Apps** on the TV.
2. Type **1 2 3 4 5** with the remote, or with the on-screen number pad on newer remotes.
3. Set **Developer mode = On**.
4. Enter your PC's IP address. You can find it on the PC with `ipconfig`, under "IPv4 Address".
5. Restart the TV completely: hold the power button until it reboots.

## 3. Connect the PC to the TV
```powershell
sdb connect <TV-IP>          # e.g. sdb connect 192.168.1.50
sdb devices                  # shows the TV's serial and model name
```
If it doesn't connect, check the IP you entered in Developer Mode, then restart the TV again.

## 4. Create a Samsung certificate (once)
A retail TV refuses apps signed with the default developer certificate.
1. In Tizen Studio, open **Tools → Certificate Manager → +**, choose **Samsung** and then **TV**.
2. Create the author certificate; you will sign in to your Samsung account.
3. Create the distributor certificate with privilege level **Public**. Make sure your TV's **DUID** is listed. While `sdb` is connected it is filled in automatically.
4. The files land in `C:\Users\<you>\SamsungCertificate\<profile>\author.p12` and `distributor.p12`.
5. In **Tools → Device Manager**, right-click the TV and choose **Permit to install applications**.

## 5. Build and install the app
Use the **Debug** build for now. The English, Hindi and numbers content is still marked *draft* until educators review it. Debug shows draft content as a labelled preview; Release deliberately refuses draft content, so you would get no feedback content.
With the Tizen VS Code extension, the tools live under `%USERPROFILE%\.tizen-extension-platform\server\sdktools\data\tools`. The steps below build the package, re-sign it with the **active Samsung certificate profile**, install it and launch it. The profile stores its passwords encrypted, so you never type them (verified on the owner's Q60C, 2026-12-09):
```powershell
cd C:\Users\<you>\source\repos\bhasha-on-samsung
$tools = "$env:USERPROFILE\.tizen-extension-platform\server\sdktools\data\tools"
$tz    = "$tools\tizen-core\tz.exe"
$sdb   = "$tools\sdb.exe"
$prof  = "$env:USERPROFILE\.tizen-extension-platform\server\sdktools\sdk-data\profile\profiles.xml"
$tv    = "<TV-IP>:26101"                     # as shown by `sdb devices`
$bin   = "src\AirLearning.Tv\bin\Debug\tizen80"

dotnet build src/AirLearning.Tv -c Debug
& $tz pack -t tpk -s <profile-name> -p $prof -b "$PWD\$bin\org.pxrair.airlearning-1.0.0.tpk" -o "$PWD\$bin\org.pxrair.airlearning-1.0.0-samsung.tpk"
& $sdb -s $tv shell 0 kill org.pxrair.airlearning       # stop the running app first
& $sdb -s $tv install "$PWD\$bin\org.pxrair.airlearning-1.0.0-samsung.tpk"   # an UPDATE: settings and pairing are kept
& $sdb -s $tv shell 0 execute org.pxrair.airlearning    # `tz run` / `was_execute` only launch web apps
```
Use `sdb install` after `kill`, not `tz install`: on the Q60C, `tz install` over the app wiped its settings and pairing, and the app sometimes stayed "not available" until it was installed a second time. The app also appears in the TV's **Apps** list as **PXR Air Learning**. Never commit certificate files or passwords.

### If the app doesn't appear or closes at once
Retail TVs give developers no logs, shell or file access. Debug builds can instead send their startup steps and any exception to the companion PC:
```powershell
dotnet build src/AirLearning.Tv -c Debug -p:DevLogHost=<PC-IP>        # then pack, install and launch as above
dotnet run --project src/AirLearning.Companion -c Release -- --tv-log  # prints [TV] lines, also saved in %LOCALAPPDATA%\PxrAirLearning\tv-log.txt
```
A startup failure also stays on the TV screen with the failing step and the exception. Release builds contain no sender.

## 6. Start the companion on the PC (webcam attached)
```powershell
dotnet run --project src/AirLearning.Companion -c Release -- --list-cameras   # check that the webcam is listed
dotnet run --project src/AirLearning.Companion -c Release                     # start; listens on port 47800
```
- The first time, Windows Firewall asks for permission. Allow **Private networks** only, and make sure your network profile is set to *Private*.
- The window should say **"Hand tracking: ready"** and show an **"Enter on TV"** address. If it says "Hand tracking UNAVAILABLE", the model files in `models/` failed verification; send me that message.

## 7. First session on the TV
1. **Camera consent**: read it and press **OK**. Nothing is captured before this.
2. **Camera setup → Companion**: type the PC's address and port 47800.
3. **Pairing**: the TV and the PC each show a 6-digit number. If the numbers match, confirm on both. If they differ, reject.
4. **Choose the camera**, then check the live preview.
5. **Calibration**: stand where your upper body and raised hand are fully visible. With the 75" TV that is about 2–2.5 metres away. Hold up your writing hand and confirm the writing area.

### Camera placement for the 75" TV
- Centre the camera on top of or just below the TV, angled slightly down towards the child's chest height.
- Put light in front of the child, never a bright window behind them.
- Use a plain background if you can.

## 8. Writing: remote keys
| Action | How |
|--------|-----|
| Pen down / up | **Finger fold** (default): point the index finger up to write; fold it down so the red dot (fingertip) goes inside the yellow circle (palm) to lift the pen and move without drawing. Alternatives in **Menu → Pen**: *Pinch*, *Dwell* (hold still) or *Remote* (hold OK). |
| Finish a letter or number | **Play/Pause**, or just pause. Numbers wait a little longer so you can write 1 then 5 for 15. |
| Undo stroke / clear / replay feedback | **Left** / **Down** / **Up** |
| Choose a mode (Free, Guided, Alphabet, Numbers, Tracing, With a grown-up) and the language | **Right** |
| Parent settings (language, pen, volume, speed, session length, high contrast, reduced motion, stop camera…) | **Menu** (from any screen) |
| Diagnostics (fps, latency, drops) | **Info** |
| Pause / resume | **Yellow** |
| Cancel / back | **Back** |

Try these:
- English **A**, **b**, **M**;
- Hindi **अ**, **क**, **कि**;
- numbers **5**, **15**, **100**, **१५**;
- something unsupported, such as a smiley. It should ask you to try again, not guess.

## 9. Run the formal checks
Work through `tests/device/`:
- `GateA` camera;
- `GateC` NUI rendering;
- `GateD` tracking and trail;
- `GateE`/`GateF`/`GateG` English, Hindi and numbers;
- `GateH` feedback;
- `GateI` privacy, offline and performance, including the 60-minute soak;
- `Modes-and-parent-controls`;
- `Tracking-reliability`.

Record every result, pass or fail, in `docs/capability-matrix.md`.

To collect real handwriting for accuracy measurement, use `tools/AirLearning.FixtureRecorder`. Only do this with written consent, including guardian consent for children. It saves trajectories only, never video.

## 10. Optional: the direct-camera build
```powershell
dotnet build src/AirLearning.Tv -c Debug -p:EnableDirectCamera=true <same certificate properties>
```
This needs the camera privilege. Retail TVs usually reject it at install time unless you have a Samsung partner certificate. If it installs, record whether the TV lists your webcam (`GateA`, V1).

## 11. Later: testing with a DSLR or mirrorless camera
- A DSLR is **not** used over its USB cable. Use its **clean HDMI output** with an **HDMI-to-USB (UVC) capture adapter** plugged into the companion PC. The camera then appears in `--list-cameras` like a webcam.
- On the camera:
  - turn on clean HDMI (no on-screen overlays);
  - set 1080p or 720p at 30 fps;
  - turn off auto power-off;
  - use the mains power adapter or a dummy battery for long sessions.
- Run `GateA` (V3) and the 60-minute soak with the DSLR, and record the adapter model and the camera model.

## 12. Troubleshooting
| Symptom | Fix |
|---------|-----|
| `tizen install` fails with a certificate or signature error | The TV's DUID is missing from the distributor certificate, or "Permit to install applications" wasn't done. |
| `sdb connect` refused | Check the PC IP in Developer Mode and reboot the TV. Both must be on the same network. |
| The TV can't reach the companion | Firewall (allow Private), network profile set to Private, no guest Wi-Fi or AP isolation, correct IP and port 47800. |
| Pairing numbers differ | Reject and retry. If it keeps happening, something on the network is interfering. |
| The trail is jumpy or drops | Add front light, move closer, and check fps and drops in **Info** diagnostics. |
| Hindi shows boxes or broken shapes | Take a photo and send it; that is a font or shaping issue (Gate F). |
| No sound | Check Menu → Volume. TTS voices for en/hi may be missing on the TV; recorded audio isn't produced yet (DEP-007). |

## Before an international release (not engineering)
1. Educator and native-speaker review of the content.
2. Recorded voice audio.
3. Licensed artwork.
4. Real-child accuracy data with consent.
5. The legal and privacy items in `docs/privacy-assessment.md`.
6. A penetration test (`docs/security-review.md`).
7. The final `docs/release-audit.md` sign-off.
