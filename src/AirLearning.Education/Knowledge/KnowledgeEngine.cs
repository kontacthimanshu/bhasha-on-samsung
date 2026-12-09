using AirLearning.Core.Session;
using AirLearning.Education.Content;
using AirLearning.Education.Contracts;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Education.Knowledge;

/// <summary>The learner's context for building feedback.</summary>
public sealed record LearningContext(LearningModeId Mode, string LanguageId, bool ReducedMotion = false, string? PreferredAssociationId = null);

/// <summary>
/// Turns a recognition result into a feedback plan, using ACTIVE content packages only (T145).
/// Every step refers to the recognized identity or value, never to a lesson target (FR-043/066).
/// - Accepted character: the canonical glyph, its name, then one association (phrase and animation).
///   Devanagari combinations such as कि reuse the base consonant's association plus the matra's name.
/// - Accepted number: the numeral as written, its name, and counting with exactly value objects;
///   place value from 10; 0 gets the zero explanation and no objects.
/// - Anything else: only reviewed retry or explanation phrases.
/// </summary>
public sealed class KnowledgeEngine
{
    private readonly ContentPackageRegistry _registry;
    public KnowledgeEngine(ContentPackageRegistry registry) => _registry = registry;

    public FeedbackPlan Plan(RecognitionResult result, LearningContext ctx)
    {
        var lang = _registry.ActiveFor(ctx.LanguageId);
        var numbers = _registry.ActiveFor("mul");
        switch (result.Outcome)
        {
            case RecognitionOutcome.Accepted when result.Number is { } n && numbers is not null:
                return NumberPlan(n, numbers, ctx, result.AttemptGeneration);
            case RecognitionOutcome.Accepted when result.Character is { } c && lang is not null:
                return CharacterPlan(c, lang, ctx, result.AttemptGeneration) ?? Retry(lang, ctx, result.AttemptGeneration, "not-sure");
            case RecognitionOutcome.OutOfRange:
                return Explanation(numbers ?? lang, ctx, result.AttemptGeneration, "out-of-range", result.Number?.Value);
            case RecognitionOutcome.Uncertain when result.Reason == "mixed-scripts":
                return Explanation(numbers ?? lang, ctx, result.AttemptGeneration, "mixed", null);
            default:
                return Retry(lang, ctx, result.AttemptGeneration, result.Outcome == RecognitionOutcome.Incomplete ? "try-again" : "not-sure");
        }
    }

    private FeedbackPlan? CharacterPlan(RecognizedCharacter c, ContentPackage pkg, LearningContext ctx, int generation)
    {
        var steps = new List<FeedbackStep>();
        var symbol = pkg.Symbol(c.SymbolId);
        ContentSymbol? associationSource = symbol;
        var names = new List<ContentSpeech>();
        if (symbol is not null) names.Add(symbol.Name);
        else
        {
            // Devanagari combination (deva.ka+i, deva.ka+aa+anusvara): base association + the names of the matra and sign.
            var parts = c.SymbolId.Split('+');
            if (parts.Length < 2) return null;
            associationSource = pkg.Symbol(parts[0]);
            if (associationSource is null) return null;
            names.Add(associationSource.Name);
            var prefix = parts[0][..(parts[0].IndexOf('.') + 1)];
            foreach (var extra in parts.Skip(1))
            {
                var part = pkg.Symbol(prefix + "m." + extra) ?? pkg.Symbol(prefix + extra);
                if (part is null) return null; // never improvise an unreviewed explanation
                names.Add(part.Name);
            }
        }
        var association = associationSource!.Associations.FirstOrDefault(a => a.AssociationId == ctx.PreferredAssociationId)
            ?? associationSource.Associations[0];

        steps.Add(new ShowGlyphStep(c.Unicode, association.Word));
        foreach (var n in names) steps.Add(new SpeakStep(pkg.ToSpeech(n, association.Locale)));
        if (symbol?.Sound is { } sound) steps.Add(new SpeakStep(pkg.ToSpeech(sound, association.Locale)));
        steps.Add(new SpeakStep(pkg.ToSpeech(association.Phrase, association.Locale)));
        steps.Add(new AnimateStep(new AnimationDefinition(association.AnimationId, AnimationKind.ObjectEntrance, ObjectId: association.ObjectId),
            new AnimationParameters(Count: 1, ReducedMotion: ctx.ReducedMotion, Label: association.Word)));
        return new FeedbackPlan(FeedbackKind.Success, c.SymbolId, null, steps, generation) { IsDraftContent = !pkg.Review.IsApproved };
    }

    private static FeedbackPlan NumberPlan(RecognizedNumber n, ContentPackage pkg, LearningContext ctx, int generation)
    {
        var entry = pkg.Number(n.Value, n.ScriptId)
            ?? throw new InvalidOperationException($"Validated numbers package has no entry for {n.ScriptId} {n.Value}.");
        var locale = n.ScriptId == "Deva" ? "hi-IN" : "en-US";
        var steps = new List<FeedbackStep>
        {
            new ShowGlyphStep(n.Text, entry.Text),
            new SpeakStep(pkg.ToSpeech(entry.Name, locale)),
        };
        var p = new AnimationParameters(Count: n.Value, GroupSize: entry.Counting.GroupSize ?? 10, ReducedMotion: ctx.ReducedMotion, Label: n.Text);
        if (n.Value == 0)
        {
            steps.Add(new SpeakStep(pkg.ToSpeech(entry.Counting.ZeroExplanation!, locale)));
            steps.Add(new AnimateStep(new AnimationDefinition(entry.Counting.AnimationId, AnimationKind.Counting, ObjectId: entry.Counting.ObjectId), p with { Count = 0 }));
        }
        else
        {
            steps.Add(new AnimateStep(new AnimationDefinition(entry.Counting.AnimationId, AnimationKind.Counting, ObjectId: entry.Counting.ObjectId), p));
            if (n.Value >= 10)
                steps.Add(new AnimateStep(new AnimationDefinition("anim.place-value", AnimationKind.PlaceValue, ObjectId: entry.Counting.ObjectId), p));
        }
        return new FeedbackPlan(FeedbackKind.Success, null, n.Value, steps, generation) { IsDraftContent = !pkg.Review.IsApproved };
    }

    /// <summary>A reviewed phrase ("well-done", "almost", …) from the language's active package, or null.</summary>
    public SpeechDefinition? Phrase(string languageId, string key)
    {
        var pkg = _registry.ActiveFor(languageId);
        var p = pkg?.Phrase($"{languageId}.{key}");
        return p is null ? null : pkg!.ToSpeech(p);
    }

    private static string Prefix(ContentPackage? pkg, LearningContext ctx) =>
        pkg?.LanguageId == "mul" ? $"num.{ctx.LanguageId}." : $"{ctx.LanguageId}.";

    private FeedbackPlan Retry(ContentPackage? pkg, LearningContext ctx, int generation, string phrase)
    {
        pkg ??= _registry.ActiveFor(ctx.LanguageId);
        var speech = pkg?.Phrase($"{ctx.LanguageId}.{phrase}") ?? pkg?.Phrase($"{ctx.LanguageId}.try-again");
        var steps = speech is null ? Array.Empty<FeedbackStep>() : new FeedbackStep[] { new SpeakStep(pkg!.ToSpeech(speech)) };
        return new FeedbackPlan(FeedbackKind.Retry, null, null, steps, generation) { IsDraftContent = pkg is { Review.IsApproved: false } };
    }

    private FeedbackPlan Explanation(ContentPackage? pkg, LearningContext ctx, int generation, string phrase, int? value)
    {
        var speech = pkg?.Phrase(Prefix(pkg, ctx) + phrase);
        if (speech is null) return Retry(_registry.ActiveFor(ctx.LanguageId), ctx, generation, "not-sure");
        // The value is reported as written (e.g. 105). It is never clipped into range (FR-064).
        var steps = new List<FeedbackStep>();
        if (value is int v) steps.Add(new ShowGlyphStep(v.ToString(System.Globalization.CultureInfo.InvariantCulture), ""));
        steps.Add(new SpeakStep(pkg!.ToSpeech(speech, ctx.LanguageId == "hi" ? "hi-IN" : "en-US")));
        return new FeedbackPlan(FeedbackKind.Explanation, null, null, steps, generation) { IsDraftContent = !pkg.Review.IsApproved };
    }
}
