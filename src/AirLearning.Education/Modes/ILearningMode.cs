using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Knowledge;
using AirLearning.Recognition.Contracts;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Education.Modes;

/// <summary>
/// A learning mode (US7/US8). It decides what kind of attempt to expect, which symbols are in play,
/// and how a recognition result turns into feedback. A mode receives the recognition result AFTER
/// recognition. It cannot influence what was recognized (FR-043).
/// </summary>
public interface ILearningMode
{
    LearningModeId Id { get; }
    AttemptKind AttemptKind { get; }
    /// <summary>The demonstrated target, if any. It is used only to compare after recognition.</summary>
    string? TargetSymbolId { get; }
    int? TargetValue { get; }
    FeedbackPlan OnResult(RecognitionResult result, KnowledgeEngine knowledge, LearningContext context);
}

/// <summary>Free Writing (T153): no target. Each result gets its own feedback.</summary>
public sealed class FreeWritingMode : ILearningMode
{
    public FreeWritingMode(AttemptKind kind = AttemptKind.Character) => AttemptKind = kind;
    public LearningModeId Id => LearningModeId.FreeWriting;
    public AttemptKind AttemptKind { get; set; }
    public string? TargetSymbolId => null;
    public int? TargetValue => null;
    public FeedbackPlan OnResult(RecognitionResult result, KnowledgeEngine knowledge, LearningContext context) => knowledge.Plan(result, context);
}
