# Device validation protocols

These protocols are run by a person on the **physical** Samsung TV, camera and companion. Under
constitution §4.5, emulator runs, synthetic inputs and mocks are never gate evidence.

Record every run in `docs/capability-matrix.md`, including the TV model and firmware (DEP-002),
camera, adapter, companion hardware, date, tester and result. A refusal or failure is a valid
finding: record the exact message; do not hide it.

| Protocol | Gate | Scenarios |
|----------|------|-----------|
| [GateA-camera-acquisition.md](GateA-camera-acquisition.md) | A — Camera acquisition | V1, V2, V3 |
| [GateC-nui-live-rendering.md](GateC-nui-live-rendering.md) | C — Tizen.NUI live rendering | V5 |
