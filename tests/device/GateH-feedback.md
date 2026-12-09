# Gate H — Learning feedback on hardware (V12)

**Status**: protocol written. Execution is BLOCKED until the TV is available (DEP-002) and the content is approved (T161). Until then, a Debug build's development preview can be used for a dry run only. It is badged "Draft content" and is not evidence.

## Setup
- Writing screen in Free Writing mode (the default). Unplug the TV's network, but keep the companion LAN link.
- Diagnostics overlay on, to see the speech provider and the rendered object counts.

## Steps
1. **TTS voices**: at startup the app logs the TV engine's voices (`LearningServices.TtsVoices`). Copy them into `docs/capability-matrix.md`, and note whether a Hindi (hi) voice exists.
2. **Letters**: write A, then B, then a lowercase a.
   - Expected: "Your writing" shows the child's own strokes, and "Printed" shows the same letter.
   - Expected: the name, then the sound, then "A for Apple" are spoken with captions, and one object animates with the word.
3. **Replay**: press Up during the speech and after it.
   - Expected: the feedback restarts from the beginning, and no two utterances ever overlap.
4. **Interrupt**: write a new letter while the feedback is still playing.
   - Expected: the old feedback stops before the new one starts.
5. **Hindi**: switch the language to Hindi, then write अ and क.
   - Expected: "अ से अनार।" plays as audio or TTS, or as a caption only if no voice exists (diagnostics shows "no-provider:hi-IN").
6. **Numbers**: in Number mode, write 5, 25 and 100. Count the objects on screen: the count must equal the value. From 10 up, place value (tens rods and ones) must match.
   - Write 0: the zero explanation plays and no objects appear.
7. **Reduced motion**: turn on reduced motion. Objects must appear without animation, carrying the same information.
8. **Not sure**: scribble something.
   - Expected: only the kind retry phrase. No glyph is shown, nothing is named, and there is no shaming wording.
9. **Offline**: steps 2–8 must all work with no internet connection.

## Record
| Item | Result | Evidence |
|------|--------|----------|
| TTS voices (en / hi) | | log |
| Letter feedback matches identity | | video |
| Replay / interrupt, no overlap | | video |
| Hindi speech provider | recorded / tts / caption-only | |
| Object counts 5 / 25 / 100 / 0 | | photo |
| Reduced motion | | video |
| Offline | | |
