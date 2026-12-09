using AirLearning.Core.Session;
using AirLearning.Education.Contracts;
using AirLearning.Education.Knowledge;
using AirLearning.Recognition.Contracts;
using AirLearning.Writing.StateMachine;

namespace AirLearning.Education.Modes;

/// <summary>
/// Shared behaviour of the modes that have a target (Guided, Alphabet, Number, Tracing, Parent-Assisted).
/// The target is consulted ONLY after recognition (FR-043). The feedback is always about what was
/// actually written, followed by a supportive comparison:
/// - the target was met: "well done", and the next exercise follows;
/// - something else was written: its own feedback, then "almost, let's try again", and the target stays;
/// - not recognized: the usual retry phrases only.
/// </summary>
public abstract class TargetedMode : ILearningMode
{
    private readonly IReadOnlyList<Exercise> _exercises;
    private int _index;

    protected TargetedMode(IReadOnlyList<Exercise> exercises) => _exercises = exercises;

    public abstract LearningModeId Id { get; }
    public virtual AttemptKind AttemptKind => Current?.Kind == ExerciseKind.Number ? AttemptKind.Number : AttemptKind.Character;
    public Exercise? Current => _exercises.Count == 0 ? null : _exercises[_index % _exercises.Count];
    public IReadOnlyList<Exercise> Exercises => _exercises;
    public string? TargetSymbolId => Current?.SymbolId;
    public int? TargetValue => Current?.Value;
    public event EventHandler<Exercise>? TargetChanged;

    /// <summary>Whether the last result met the target (for the UI and diagnostics).</summary>
    public bool? LastMatched { get; private set; }

    public void Next() { if (_exercises.Count > 0) { _index = (_index + 1) % _exercises.Count; TargetChanged?.Invoke(this, Current!); } }
    public void Previous() { if (_exercises.Count > 0) { _index = (_index - 1 + _exercises.Count) % _exercises.Count; TargetChanged?.Invoke(this, Current!); } }
    protected void Select(int index) { _index = Math.Clamp(index, 0, Math.Max(0, _exercises.Count - 1)); if (Current is { } c) TargetChanged?.Invoke(this, c); }

    public virtual FeedbackPlan OnResult(RecognitionResult result, KnowledgeEngine knowledge, LearningContext context)
    {
        var plan = knowledge.Plan(result, context); // identity feedback first, never the target's
        if (result.Outcome != RecognitionOutcome.Accepted || Current is null) { LastMatched = null; return plan; }
        var matched = Current.Kind == ExerciseKind.Number
            ? result.Number?.Value == Current.Value
            : result.Character?.SymbolId == Current.SymbolId;
        LastMatched = matched;
        var phrase = knowledge.Phrase(context.LanguageId, matched ? "well-done" : "almost");
        var steps = phrase is null ? plan.Steps : plan.Steps.Append(new SpeakStep(phrase)).ToList();
        if (matched) Next();
        return plan with { Steps = steps };
    }
}

/// <summary>Guided Learning: a demonstrated target is reproduced; evaluated on the child's own writing.</summary>
public sealed class GuidedMode : TargetedMode
{
    public GuidedMode(IReadOnlyList<Exercise> exercises) : base(exercises) { }
    public override LearningModeId Id => LearningModeId.Guided;
}

/// <summary>Alphabet Learning: the language's letters in teaching order.</summary>
public sealed class AlphabetMode : TargetedMode
{
    public AlphabetMode(ExerciseCatalog catalog, string languageId, int difficulty = 5) : base(catalog.Letters(languageId, difficulty)) { }
    public override LearningModeId Id => LearningModeId.Alphabet;
    public override AttemptKind AttemptKind => AttemptKind.Character;
}

/// <summary>Number Learning: 0–100 in bands, in the language's numerals; attempts are whole numbers.</summary>
public sealed class NumberMode : TargetedMode
{
    public NumberMode(ExerciseCatalog catalog, string languageId, int difficulty = 5) : base(catalog.Numbers(languageId, difficulty)) { }
    public override LearningModeId Id => LearningModeId.Number;
    public override AttemptKind AttemptKind => AttemptKind.Number;
}

/// <summary>The outline shown in Tracing mode. It is display-only and never part of the child's strokes.</summary>
public sealed record TracingOutline(string Text, string? ScriptId)
{
    public bool IsDemonstration => true;
}

/// <summary>
/// Tracing: the child follows an outline of the target. The outline is a separate display object.
/// It is never added to the writing state machine, so recognition sees only the child's own trail (FR-081).
/// </summary>
public sealed class TracingMode : TargetedMode
{
    public TracingMode(IReadOnlyList<Exercise> exercises) : base(exercises) { }
    public override LearningModeId Id => LearningModeId.Tracing;
    public TracingOutline? Outline => Current is { } c ? new TracingOutline(c.Text, c.ScriptId) : null;
}

/// <summary>
/// Parent-Assisted: the parent picks the exercise with the remote. Parent actions change only the
/// target. They never create strokes, and the parent's hand is excluded by the active-learner lock (FR-082).
/// </summary>
public sealed class ParentAssistedMode : TargetedMode
{
    public ParentAssistedMode(IReadOnlyList<Exercise> exercises) : base(exercises) { }
    public override LearningModeId Id => LearningModeId.ParentAssisted;

    public void Choose(Exercise exercise)
    {
        var i = Exercises.ToList().IndexOf(exercise);
        if (i < 0) throw new ArgumentException("Not an exercise of this mode.", nameof(exercise));
        Select(i);
    }
}

/// <summary>Creates any of the six modes for a language (used by the TV composition root).</summary>
public sealed class LearningModeFactory
{
    private readonly ExerciseCatalog _catalog;
    public LearningModeFactory(ExerciseCatalog catalog) => _catalog = catalog;

    public ILearningMode Create(LearningModeId id, string languageId, int difficulty = 5)
    {
        var letters = _catalog.Letters(languageId, difficulty);
        var mixed = letters.Concat(_catalog.Numbers(languageId, Math.Min(difficulty, 2))).ToList();
        return id switch
        {
            LearningModeId.FreeWriting => new FreeWritingMode(),
            LearningModeId.Guided => new GuidedMode(letters),
            LearningModeId.Alphabet => new AlphabetMode(_catalog, languageId, difficulty),
            LearningModeId.Number => new NumberMode(_catalog, languageId, difficulty),
            LearningModeId.Tracing => new TracingMode(letters),
            LearningModeId.ParentAssisted => new ParentAssistedMode(mixed),
            _ => throw new ArgumentOutOfRangeException(nameof(id)),
        };
    }
}
