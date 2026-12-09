# Test fixtures (T035)

## Trajectory fixtures (`trajectories/recorded/`, `trajectories/synthetic/`)

One JSON file per writing attempt:

```json
{
  "source": "recorded",            // REQUIRED: "recorded" | "synthetic"
  "consentRef": "CONSENT-2027-004", // REQUIRED for recorded fixtures (DEP-008); no names
  "writerId": "w07",               // pseudonymous, never a name
  "handedness": "right",
  "script": "Latn",                // ISO 15924
  "label": "latn.A",               // ground-truth symbol id, or "number:15"
  "strokes": [ [[x, y, tMs], ...], ... ]   // WritingCanvas space (0..1, y down), time in ms
}
```

Rules:
- Fixtures without a `source` label are rejected by `FixtureLoader`.
- Recorded fixtures hold **trajectories only**, never images. They are captured with the dev-only
  `tools/AirLearning.FixtureRecorder`, and only with documented consent.
- Synthetic fixtures are engineering signals. Evaluation reports always show recorded and synthetic
  results separately, and synthetic results are never gate evidence.

## Frame fixtures (`frames/synthetic/`)

PNG frames used only for synthetic tests of the vision pipeline. No camera images of people are
stored in the repository.

## PXR vectors (`pxr-vectors/`)

Reference vectors from the authoritative PXR specification (DEP-001). See `src/Pxr.Codec/README.md`.
