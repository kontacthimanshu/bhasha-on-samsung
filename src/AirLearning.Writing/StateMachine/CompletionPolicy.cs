using AirLearning.Core.Settings;
using AirLearning.Writing.Model;

namespace AirLearning.Writing.StateMachine;

/// <summary>
/// When an attempt is complete (T132):
/// - a character completes after the idle timeout (default 1200 ms);
/// - a number after the inter-digit timeout (default 1500 ms), so "1" then "5" becomes 15;
/// - the remote Done commits immediately.
/// Timeouts come from the parent configuration. A lone dot or a tiny mark is never committed by
/// timeout alone, because it is usually the first part of a longer symbol, such as the dot of "i".
/// </summary>
public sealed class CompletionPolicy : ICompletionPolicy
{
    public CompletionPolicy(double minInkExtent = 0.04) => MinInkExtent = minInkExtent;

    public double MinInkExtent { get; }

    /// <summary>
    /// With the finger-fold pen, the pen is lifted on purpose to move to the next stroke, to go back over an earlier line
    /// (the pillar of B), or simply to think. No pause length tells "between strokes" from "finished", so a letter is
    /// never finished by a timeout: the learner (or a parent) presses OK or Play/Pause. Other pens keep the parent's waits.
    /// </summary>
    public static readonly TimeSpan NoAutoCompletion = TimeSpan.MaxValue;

    public static WritingTimings TimingsFrom(ParentConfiguration c) => c.PenMechanism == PenMechanism.FingerFold
        ? new(NoAutoCompletion, NoAutoCompletion, TimeSpan.FromSeconds(1))
        : new(TimeSpan.FromMilliseconds(c.CharacterCompletionMs), TimeSpan.FromMilliseconds(c.NumberCompletionMs), TimeSpan.FromSeconds(1));

    public static AirWritingStateMachine CreateMachine(ParentConfiguration c) => new(TimingsFrom(c), new CompletionPolicy());

    public bool IsIncomplete(IReadOnlyList<IReadOnlyList<TrajectoryPoint>> strokes, AttemptKind kind)
    {
        var pts = strokes.SelectMany(s => s).Select(p => p.Position).ToList();
        if (pts.Count == 0) return true;
        var extent = Math.Max(pts.Max(p => p.X) - pts.Min(p => p.X), pts.Max(p => p.Y) - pts.Min(p => p.Y));
        return extent < MinInkExtent;
    }
}
