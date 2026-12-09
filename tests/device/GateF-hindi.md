# Gate F — Hindi / Devanagari on hardware (V10)

**Status**: protocol written; execution BLOCKED until a declared physical TV is available (DEP-002) and the inventory is approved (DEP-003).
**Evidence rule (§4.5)**: only real air writing by real learners counts, reviewed by a Hindi educator.

## V10.1 — Shaped rendering (visual check on the 65" TV)

Show these strings from the app's comparison card (Printed side). A native reader confirms each:

| String | Must look like | Common failure |
|--------|----------------|----------------|
| कि | ि drawn to the LEFT of क, joined at the headline | ि after क (no shaping) |
| क्ष | a single conjunct glyph | क + ् + ष shown separately |
| कं / माँ / दुः | dot above / candrabindu above / visarga after | sign misplaced |
| श्र, त्र, ज्ञ | conjunct glyphs | broken halant forms |

PASS if every row looks correct with the bundled Noto Sans Devanagari font.

## V10.2 — Recognition of real writing

1. Record fixtures (`tools/AirLearning.FixtureRecorder --script Deva`), using consent references. Cover the approved inventory. Include the similar pairs ब/व, घ/ध, म/भ, प/ष and matra combinations, with the headline written both first and last.
2. Run `HindiRecognitionFixtureTests`. Copy `docs/evaluation/hindi-latest.md` to `docs/evaluation/gate-f-hindi.md`.
3. PASS criteria (owner/educator may tighten them):
   - Wrong-acceptance ≤ 3% overall, and 0 wrong acceptances between the similar pairs (they must be separated or rejected).
   - Correct-acceptance ≥ 80% for the approved inventory.
4. Replace the rough draft templates (`scripts/gen_deva_templates.py`) with shapes measured from the recorded data. Use a writer-disjoint held-out set.

## Record

| Item | Result | Evidence |
|------|--------|----------|
| Shaping (V10.1) | | photo |
| Writers / attempts | | |
| Correct / wrong / rejected | | |
| Similar-pair confusions | | |
