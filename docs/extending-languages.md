# Extending languages, scripts and content

The camera, PXR, stroke and session code never changes when a language is added (FR-047/048, Principle X).
Everything language-specific goes through three contracts.

| Contract | Where | What it owns |
|----------|-------|--------------|
| `IScriptPack` | `src/AirLearning.Languages.<Name>/` | Symbols (with multi-code-point Unicode), writing direction, stroke templates, structural rules, confusion groups, extra script-specific recognizers, `ComposeUnicode` |
| `ILanguagePack` | same assembly | Language id, locales, the scripts it uses, the content package path |
| Content package | `content/<lang>/package.json` (+ `audio/`, `demos/`) | Names, associations, phrases, audio, animations and the review status. Validated against `specs/001-pxr-air-learning/contracts/content-package.schema.json` |

## 1. Add a script pack
1. Create `src/AirLearning.Languages.<Name>/<Name>.csproj`. It may reference **only** `AirLearning.Recognition` (which brings Core, Writing and Pxr.Core). `ExtensibilityRulesTests` fails if it references Capture, Vision, Companion, Tizen, Tv or Education.
2. Implement `IScriptPack`:
   - `Definition`: `ScriptDefinition(scriptId, name, WritingDirection, symbols)`.
     - Symbol ids are `<script-prefix>.<name>`.
     - `Unicode` may hold several code points; never assume one `char`.
     - Combinations list their `Components`.
   - `Templates`: one or more `SymbolTemplate`s per symbol, in 0..1 canvas space with y down. Generate them with a script under `scripts/` (see `gen_deva_templates.py`) and embed them as JSON.
   - `Rules` (optional): `IStructuralRules` for script geometry (e.g. the Devanagari headline).
   - `AdditionalRecognizers` (optional): for compositional scripts (see `DevanagariSyllableRecognizer`).
   - `ConfusionGroups`: symbols that shape alone cannot separate. These yield `Uncertain`, never a guess.
   - `ComposeUnicode`: logical (storage) order. Direction affects only display.
3. Expose a `RecognitionProfile` (weights, acceptance thresholds) and a `CreateRecognizer(rasterizer)` helper.
4. Register it in `LanguagePackRegistry`, either explicitly or with `Discover(assembly)`. Registration validates ids, components and templates; rejected packs are listed in `Rejected` with reasons.

## 2. Add a language pack
Implement `ILanguagePack`, which names the language id (BCP 47), locales and script ids. Its scripts must be registered first.

## 3. Add or update a content package
1. Generate or edit `content/<lang>/package.json`. Run `dotnet run --project tools/AirLearning.ContentValidator -- content/<lang>` until it says `Valid`.
2. Supply recorded audio (preferred) or mark phrases `ttsAllowed`. Every asset needs a license, an owner and a sha256.
3. **Review**: an educator and a native-language reviewer approve it, which sets `review.status = approved` with the reviewer roles and date. Drafts are never activated in release builds.
4. **Version**: raise `version`. The registry activates a package only if it is valid, approved and **newer** than the active one. The old version becomes `Superseded`; an invalid or draft update leaves the old one active (`ContentUpdateTests`).

## 4. Required tests for a new language
- A pack test like `EnglishPackTests` or `DevanagariStructuralRuleTests`: inventory, Unicode, composition.
- A recognition fixture test that writes `docs/evaluation/<lang>-latest.md`. Synthetic results are labelled synthetic; real accuracy needs authorized recordings (FixtureRecorder, DEP-008).
- The content validator passes, and `OfflineResourceTests` and `PhraseToneTests` cover the new package.
- The regressions still pass: all of `dotnet test AirLearning.sln`.
- `ExtensionPackTests` shows the minimum: an isolated RTL pack with a 3-code-point character and a vertical pack.

## 5. Review steps before release
1. Native-language reviewer: inventory, glyph shapes, pronunciation, phrase tone.
2. Educator: teaching order, associations, age-appropriateness.
3. Device gate: fonts render correctly (complex shaping) on the target TV, and TTS or recorded audio plays (Gate H protocol).
4. Record the results in `docs/capability-matrix.md` and `docs/dependency-register.md` (fonts, audio licenses).
