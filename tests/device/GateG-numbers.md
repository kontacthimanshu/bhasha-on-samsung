# Gate G — Numbers 0–100 on hardware (V11)

**Status**: protocol written. Execution is BLOCKED until a declared physical TV is available (DEP-002). The Hindi number names also need review (DEP-003).
**Evidence rule (§4.5)**: only real air writing counts. The automated all-values test proves content and value mapping, not recognition accuracy.

## Setup
- Writing screen in **Number** mode (Parent settings → mode). Inter-digit timeout default is 1500 ms.
- Both scripts: run once with English (Latn digits) and once with Hindi (Devanagari digits).

## Steps
1. **Single digits**: each learner writes 0–9 and ०–९ twice.
2. **Multi-digit numbers**: write 15, 27, 50, 99 and 100, and १५, २७, ५०, ९९ and १००. Pause naturally between digits, but stay under the timeout.
   - Expected: ONE number is committed, not separate digits.
3. **Timeout behaviour**: write "1", wait longer than the timeout, then write "5".
   - Expected: two separate attempts.
   - Then write "1" and press **Play/Pause (Done)** right away. Expected: it commits immediately.
4. **Range**: write 105.
   - Expected: the range is explained ("zero to one hundred"). The value is never changed to 100 or 10.
5. **Mixed scripts**: write "1" followed by "५".
   - Expected: a supportive retry prompt (DEP-010 policy).
6. **Zero**: write 0 and ०.
   - Expected: the zero explanation plays (empty basket) and no objects are counted.
7. **Counting check**: for 5, 25 and 100, count the animated objects on the TV.
   - The count must equal the value. 100 is shown in groups of 10.
8. Record fixtures (`tools/AirLearning.FixtureRecorder --mode number`) with consent references, then run `DigitRecognitionFixtureTests`. Copy `docs/evaluation/numbers-latest.md` to `docs/evaluation/gate-g-numbers.md`.

## PASS criteria (owner/educator may tighten)
- Whole-number wrong acceptance ≤ 3%. A single wrong value spoken to the child counts as a failure.
- Every number entry that is shown matches the written value: text, name and count.
- Steps 3–6 behave exactly as expected.

## Record
| Item | Result | Evidence |
|------|--------|----------|
| Writers / attempts | | |
| Single digits correct / wrong / rejected (Latn, Deva) | | |
| Whole numbers correct / wrong / rejected | | |
| Timeout & Done behaviour | | video |
| 105 / mixed / zero | | video |
| Object counts (5, 25, 100) | | photo |
