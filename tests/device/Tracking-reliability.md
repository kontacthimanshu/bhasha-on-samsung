# Tracking reliability evaluation (FR-026, quickstart V20)

**Status**: protocol written. Execution is BLOCKED until the TV is available (DEP-002) and authorized participants (with guardian consent where needed) are available (DEP-008).

## Conditions (each one is a cell)
- **Lighting**:
  - bright daylight;
  - normal room light (about 300 lux);
  - dim (about 50 lux);
  - backlit (window behind the learner).
- **Skin tone**: Monk Skin Tone scale groups 1–3, 4–6 and 7–10. Use consenting participants only, and record the group, never images.
- **Background**: plain wall; busy (bookshelf, patterned); moving (another person walking).
- **Hand size**: child (5–8 years) and adult.
- **Clothing**: bare forearm; long sleeve; patterned sleeve.

## Procedure per cell
1. The participant writes 10 predefined shapes (a line, a circle, "A", "क", "15").
2. Record the session with `tools/AirLearning.FixtureRecorder --consent <ref> --writer <anon-id>`. This saves trajectories only.
3. Compute from the fixtures and diagnostics:
   - **tracking-loss rate**: lost frames ÷ frames while the pen is down;
   - **fingertip jitter**: RMS distance from a smoothed path while the hand is held still for 2 s;
   - **false pen-down rate**: pen-down events while the learner is not writing (2 minutes of idle hand movement).

## Acceptance
- No cell may be worse than 2× the best cell on any metric.
- Tracking loss must be ≤ 5% in normal room light for every skin-tone group.
- Any cell that fails is a release blocker until it is mitigated: exposure guidance, model change, or a documented limitation approved by the owner.

Report: `docs/evaluation/tracking-reliability.md` (one table per metric, condition × group).
