using AirLearning.Core.Privacy;

namespace AirLearning.Education.Contracts;

/// <summary>Reviewed text and (preferably) validated recorded audio for one utterance (FR-065).</summary>
[DataLifetime(DataLifetime.Package)]
public sealed record SpeechDefinition(string SpeechId, string Text, string Locale, string? AudioPath = null, string? AudioSha256 = null);

public sealed record SpeechOptions(double Volume = 0.8, double Rate = 1.0);

public interface ISpeechProvider
{
    /// <summary>"recorded" or "tizen-tts".</summary>
    string ProviderId { get; }
    bool CanSpeak(SpeechDefinition speech);
    /// <summary>Completes only when playback has actually finished (no fake completion, §4.5).</summary>
    Task SpeakAsync(SpeechDefinition speech, SpeechOptions options, CancellationToken ct);
}

public enum AnimationKind { ObjectEntrance, Counting, PlaceValue, LetterAnimate, StrokeDemo, Reinforcement }

[DataLifetime(DataLifetime.Package)]
public sealed record AnimationDefinition(string AnimationId, AnimationKind Kind, string? AssetPath = null, string? ObjectId = null);

/// <summary>Runtime animation parameters. For Counting, <see cref="Count"/> must equal the recognized value (FR-063).</summary>
public sealed record AnimationParameters(int Count = 0, int GroupSize = 10, int DurationMs = 2500, bool ReducedMotion = false, string? Label = null);

[DataLifetime(DataLifetime.Package)]
public sealed record EducationalAssociation(string AssociationId, string Word, SpeechDefinition Phrase, string ObjectId, string AnimationId);

public enum FeedbackKind { Success, Retry, Explanation }

public abstract record FeedbackStep;
public sealed record ShowGlyphStep(string Unicode, string Caption) : FeedbackStep;
public sealed record SpeakStep(SpeechDefinition Speech) : FeedbackStep;
public sealed record AnimateStep(AnimationDefinition Animation, AnimationParameters Parameters) : FeedbackStep;

/// <summary>
/// What to show and say for one recognition result. Every step refers to the same identity
/// (<see cref="SymbolId"/>) or value (<see cref="NumberValue"/>) (FR-066/070).
/// </summary>
public sealed record FeedbackPlan(FeedbackKind Kind, string? SymbolId, int? NumberValue, IReadOnlyList<FeedbackStep> Steps, int AttemptGeneration)
{
    /// <summary>True when built from an unreviewed DRAFT package (development preview only). The UI labels it as such.</summary>
    public bool IsDraftContent { get; init; }
}

public interface IFeedbackSequencer
{
    /// <summary>Cancels any running plan, then plays this one; speech never overlaps (FR-068).</summary>
    Task PlayAsync(FeedbackPlan plan, CancellationToken ct);
    /// <summary>Replays the last plan from the start.</summary>
    Task ReplayAsync(CancellationToken ct);
    FeedbackPlan? Current { get; }
}

public interface IAnimationDirector
{
    /// <summary>Plays an animation; returns the number of objects actually rendered (FR-063).</summary>
    Task<int> PlayAsync(AnimationDefinition animation, AnimationParameters parameters, CancellationToken ct);
}
