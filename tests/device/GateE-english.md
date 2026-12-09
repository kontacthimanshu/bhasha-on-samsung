# Gate E — English letters on hardware (V8, V9)

**Status**: protocol written; execution BLOCKED until a declared physical TV is available (DEP-002), and recorded fixtures with consent exist (DEP-008).
**Evidence rule (§4.5)**: only real air writing by real learners counts. Synthetic results in `docs/evaluation/english-latest.md` are not evidence.

## V8 — Recognition of real writing

1. Record fixtures with `tools/AirLearning.FixtureRecorder`, using consent references. Aim for at least 10 writers aged 4–8 (left- and right-handed), and at least 3 attempts per letter for all 52 letters, A–Z and a–z.
2. Run `dotnet test tests/AirLearning.Recognition.Tests --filter EnglishRecognitionFixtureTests`. Copy the regenerated `docs/evaluation/english-latest.md` to `docs/evaluation/gate-e-english.md`.
3. PASS criteria (owner may tighten them):
   - Wrong-acceptance rate ≤ 2% overall and ≤ 5% for any single letter. A wrong acceptance is the system confidently naming the wrong letter, which is worse than asking for a retry.
   - Correct-acceptance rate ≥ 85% overall.
   - Confusable pairs (O/o/0, l/I/1, c/C, s/S, v/V, w/W, x/X, z/Z) may come out Uncertain. Record how often.
4. Add the templates that the recorded data shows are missing (`scripts/gen_latn_templates.py`), then rerun. Never tune on the test split: keep a writer-disjoint held-out set.

## V9 — On the TV

1. In Free Writing, write A, B, a and b on the 65" TV. Check that the comparison card shows your own drawing ("Your writing") next to the printed letter ("Printed").
2. Write "a" small and "A" large. The case must be kept: "a" is never shown as "A".
3. Write a vertical line. Expect a retry prompt (l/I/1 are ambiguous), not a confident answer.
4. Time from Done to result: p95 ≤ 700 ms on the companion path (NFR, diagnostics screen).

## Record

| Item | Result | Evidence |
|------|--------|----------|
| Writers / attempts | | |
| Correct / wrong / rejected (overall) | | |
| Worst letter (wrong %) | | |
| Case preserved (V9.2) | | |
| Done→result p95 | | |
