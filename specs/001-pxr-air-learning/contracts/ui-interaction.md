# Contract: TV UI Interaction

**Feature**: [../spec.md](../spec.md) | **Data model**: [../data-model.md](../data-model.md)

The application's user-facing contract on a 1920×1080 Tizen.NUI surface, operated by the Samsung
remote plus air-writing. Layout details are left to design. The behaviors below are mandatory.

## Screens

| Screen | Purpose | Must provide |
|--------|---------|--------------|
| Welcome / Camera consent | Parent authorizes the camera (FR-086) | Clear explanation, Allow / Not now; no capture before Allow |
| Camera setup | Choose provider/camera, pair companion, test preview | Capability info, negotiated mode, error explanations (US1) |
| Learner & calibration | Select the active learner; calibrate the writing region | Shows detected hands; parent selects with the remote; region drawn on preview |
| Mode select | Six modes + language | Large focusable tiles |
| Writing (all modes) | Preview + trail + feedback | Camera indicator, preview-mode toggle, pen-state indicator, undo/clear/cancel, pause |
| Feedback overlay | Canonical glyph beside the child's drawing, animation, replay | Child drawing and canonical glyph visually distinct (FR-022/072) |
| Parent settings | All FR-079 settings | PIN-free but remote-only; reachable from any screen |
| Diagnostics (parent/maintainer) | Aggregated stats only | No images or coordinates |

## Remote key map (default; remappable)

| Key | Writing screen action |
|-----|-----------------------|
| OK / Enter (held ≥ 250 ms) | Pen-down while held (only when `penMechanism = Remote`); release → pen-up |
| OK / Enter (press < 250 ms) | `penMechanism = Remote`: **ignored** (no stroke, no commit). Other mechanisms: commit attempt ("done") |
| Play/Pause (▶❚❚) | Commit attempt ("done") in every pen mode |
| Back | Cancel current attempt; on empty canvas → leave screen |
| Left | Undo last stroke |
| Down | Clear canvas |
| Up | Replay feedback |
| Red (A) | Toggle preview visibility (capture continues; indicator stays on) |
| Green (B) | Cycle preview mode (mirrored / non-mirrored / canvas-only / split) |
| Yellow (C) | Pause / resume |
| Blue (D) | **Stop camera immediately** (FR-086) |
| Menu / Settings | Parent settings |

Exact key availability differs by remote model and is verified at Gate C and recorded in the
capability matrix. If a remote lacks Play/Pause, an on-screen **Done** button (focusable,
activated with OK) replaces it. The 250 ms hold threshold is a parent setting (range 150–600 ms),
so a short press can never be read as both a tiny stroke and "done" (research.md R4).

## Indicators (always visible on the writing screen)

- **Key legend**: a compact, always-visible legend labels the active keys with icon + text, at
  least **▶❚❚ Done**, **Yellow Pause**, **Blue Stop camera** and **← Undo**, so that Play/Pause is
  never mistaken for pause. Its comprehension is checked with parents during Gate C (V5).

- **Camera indicator**: on whenever `captureActive`, including when the preview is hidden.
  It shows an icon **and** a text label, never colour alone.
- **Pen indicator**: up / down / tracking-lost, shown with icon + shape change.
- **Learner lock**: shows which hand is tracked; becomes "Please hold still / select learner" on
  ambiguity.

## Feedback language rules

- Uncertain results use encouraging prompts from the reviewed `phrases` content ("Let's try that
  again together!"). Words implying failure or blame are never used (FR-078).
- A retry prompt is never followed by a guessed answer.

## Accessibility

- Minimum body text 32 px at 1080p, primary labels ≥ 48 px. Contrast ratio ≥ 4.5:1 (≥ 7:1 for
  feedback text).
- Reduced-motion setting replaces motion animations with static or cross-fade variants. No
  flashing above 3 Hz.
- Every action reachable by air gesture is also reachable by remote, and the reverse.
- Calibration supports seated and standing children. The default writing region is within comfortable
  arm reach (no overhead reaching).
