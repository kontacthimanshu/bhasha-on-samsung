using AirLearning.Recognition.Contracts;
using AirLearning.Recognition.Templates;
using AirLearning.Writing.Model;
using AirLearning.Writing.Rasterization;

namespace AirLearning.Recognition.Numbers;

/// <summary>DEP-010 policy (research.md R6), read from configuration; the educator review may change it.</summary>
public sealed record NumberPolicy(bool MixedScriptsUncertain = true, bool StripLeadingZeros = true, int MaxDigits = 3);

/// <summary>
/// Assembles a written number from its digits (T131, FR-059–FR-064):
/// - the <see cref="DigitSegmenter"/> splits the strokes into left-to-right digit groups;
/// - each group is recognized by a fusion recognizer restricted to one script's digits;
/// - the whole number must read consistently in ONE script (mixed scripts → Uncertain, policy);
/// - the value is computed from digit identities only and never clamped (105 → OutOfRange 105);
/// - <see cref="RecognizedNumber.Text"/> keeps the script as written (१५), separate from the value.
/// </summary>
public sealed class NumberAssembler : INumberAssembler
{
    private readonly DigitSegmenter _segmenter;
    private readonly CharacterRasterizer _rasterizer;
    private readonly Dictionary<string, FusionRecognizer> _byScript = new();

    public NumberAssembler(CharacterRasterizer rasterizer, NumberPolicy? policy = null, DigitSegmenter? segmenter = null)
    {
        _rasterizer = rasterizer;
        _segmenter = segmenter ?? new DigitSegmenter();
        Policy = policy ?? new NumberPolicy();
    }

    public NumberPolicy Policy { get; }

    private FusionRecognizer For(string scriptId)
    {
        if (!_byScript.TryGetValue(scriptId, out var r))
            _byScript[scriptId] = r = FusionRecognizer.FromTemplates(DigitScripts.TemplatesFor(scriptId), _rasterizer,
                confusionGroups: scriptId == "Latn" ? new IReadOnlyList<string>[] { new[] { "latn.digit.1", "latn.digit.7" } } : null);
        return r;
    }

    public RecognitionResult Assemble(IReadOnlyList<WritingStroke> strokes, IReadOnlyList<ScriptDefinition> digitScripts, RecognitionProfile profile, int attemptGeneration)
    {
        RecognitionResult Result(RecognitionOutcome o, RecognizedNumber? n, IReadOnlyList<RecognitionCandidate> c, string? reason) =>
            new(o, c, null, n, profile.AcceptMin, profile.MarginMin, attemptGeneration, reason);

        var groups = _segmenter.Segment(strokes);
        if (groups.Count == 0) return Result(RecognitionOutcome.Incomplete, null, Array.Empty<RecognitionCandidate>(), "no-digits");

        // Read the whole number once per script; keep readings where every digit is accepted.
        var readings = new List<(string Script, List<RecognitionResult> Digits, double Score)>();
        var perGroupBest = new List<RecognitionCandidate?>();
        foreach (var script in digitScripts.Select(s => s.ScriptId).Distinct())
        {
            var def = DigitScripts.ForScript(script);
            var digits = groups.Select(g =>
            {
                using var canvas = _rasterizer.Rasterize(g);
                return For(script).Recognize(new RecognitionInput(canvas, g, def, attemptGeneration), profile);
            }).ToList();
            if (digits.All(d => d.Outcome == RecognitionOutcome.Accepted))
                readings.Add((script, digits, digits.Average(d => d.Top!.Score)));
            for (var i = 0; i < digits.Count; i++)
            {
                if (perGroupBest.Count <= i) perGroupBest.Add(null);
                if (digits[i].Outcome == RecognitionOutcome.Accepted && (perGroupBest[i] is null || digits[i].Top!.Score > perGroupBest[i]!.Score))
                    perGroupBest[i] = digits[i].Top;
            }
        }

        var candidates = perGroupBest.Where(c => c is not null).Select(c => c!).ToList();
        if (readings.Count == 0)
        {
            // Every digit is readable but only across scripts: mixed numerals (policy: ask again).
            var mixed = perGroupBest.All(c => c is not null) && perGroupBest.Select(c => c!.SymbolId[..4]).Distinct().Count() > 1;
            if (mixed && Policy.MixedScriptsUncertain) return Result(RecognitionOutcome.Uncertain, null, candidates, "mixed-scripts");
            return Result(RecognitionOutcome.Uncertain, null, candidates, "digit-unclear");
        }

        // Prefer the strongest single-script reading; the first listed script wins near-ties.
        var order = digitScripts.Select(s => s.ScriptId).ToList();
        var best = readings.OrderByDescending(r => r.Score).ThenBy(r => order.IndexOf(r.Script)).First();
        var near = readings.FirstOrDefault(r => r.Script != best.Script && best.Score - r.Score < 0.05 && order.IndexOf(r.Script) < order.IndexOf(best.Script));
        if (near.Digits is not null) best = near;

        var ids = best.Digits.Select(d => d.Character!.SymbolId).ToList();
        var values = best.Digits.Select(d => DigitScripts.ForScript(best.Script).Find(d.Character!.SymbolId)!.DigitValue!.Value).ToList();
        if (values.Count > Policy.MaxDigits)
            return Result(RecognitionOutcome.OutOfRange, new RecognizedNumber(int.MaxValue, string.Concat(best.Digits.Select(d => d.Character!.Unicode)), best.Script, ids),
                best.Digits.Select(d => d.Top!).ToList(), "too-many-digits");
        var value = values.Aggregate(0, (acc, d) => acc * 10 + d);
        var text = Policy.StripLeadingZeros ? DigitScripts.Text(value, best.Script) : string.Concat(best.Digits.Select(d => d.Character!.Unicode));
        var number = new RecognizedNumber(value, text, best.Script, ids);
        var tops = best.Digits.Select(d => d.Top!).ToList();
        return Result(number.InSupportedRange ? RecognitionOutcome.Accepted : RecognitionOutcome.OutOfRange, number, tops,
            number.InSupportedRange ? null : "outside-0-100");
    }
}
