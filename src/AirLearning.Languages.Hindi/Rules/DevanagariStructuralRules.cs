using AirLearning.Core.Primitives;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Languages.Hindi;

/// <summary>Where a component sits relative to the syllable body (FR-056).</summary>
public enum ComponentRole { Headline, Body, Above, Below, BarRight, BarLeft, HookedBarRight, HookedBarLeft, Dot, Unknown }

/// <summary>One drawn component (a stroke segment) and its role.</summary>
public sealed record DevanagariComponent(int Index, IReadOnlyList<Point2> Points, RectF Box, ComponentRole Role);

/// <summary>The structural layout of a Devanagari drawing: headline, body box and classified components.</summary>
public sealed record DevanagariLayout(double? HeadlineY, RectF Body, IReadOnlyList<DevanagariComponent> Components)
{
    public bool HasHeadline => HeadlineY is not null;
    public IEnumerable<DevanagariComponent> WithRole(ComponentRole r) => Components.Where(c => c.Role == r);
}

/// <summary>
/// Devanagari structural analysis (T118):
/// - the शिरोरेखा is the top horizontal component (or the horizontal top part of the longest stroke);
/// - each remaining component is classified by its position relative to the consonant body:
///   above (े ै ँ ं), below (ु ू ृ ्), a bar after the body (ा, ो ौ, ी when hooked), or a bar before it (ि when hooked);
/// - order-independent: components are analysed by geometry, never by the order they were written.
/// <see cref="Score"/> adds headline/no-headline compatibility to the fused candidate scores.
/// </summary>
public sealed class DevanagariStructuralRules : IStructuralRules
{
    public static DevanagariLayout Analyze(IReadOnlyList<IReadOnlyList<Point2>> segments)
    {
        var comps = segments.Where(s => s.Count > 0).Select((s, i) => (Index: i, Points: s, Box: Box(s))).ToList();
        if (comps.Count == 0) return new DevanagariLayout(null, default, Array.Empty<DevanagariComponent>());
        var all = Box(comps.SelectMany(c => c.Points).ToList());
        var size = Math.Max(all.Width, all.Height);

        // Headline: a flat, wide component whose y is in the upper part of the drawing.
        var headline = comps
            .Where(c => c.Box.Width >= 0.35 * all.Width && c.Box.Height <= Math.Max(0.12 * c.Box.Width, 0.04 * size)
                        && c.Box.Y + c.Box.Height / 2 <= all.Y + 0.45 * all.Height)
            .OrderByDescending(c => c.Box.Width).Cast<(int, IReadOnlyList<Point2>, RectF)?>().FirstOrDefault();
        double? hy = headline is { } h ? h.Item3.Y + h.Item3.Height / 2 : null;

        var roles = new Dictionary<int, ComponentRole>();
        if (headline is { } hl) roles[hl.Item1] = ComponentRole.Headline;
        var dotSize = 0.09 * size;
        foreach (var c in comps.Where(c => !roles.ContainsKey(c.Index)))
            if (Math.Max(c.Box.Width, c.Box.Height) < dotSize) roles[c.Index] = ComponentRole.Dot;

        // Bars: components whose part BELOW the headline is near-vertical and spans most of the body height.
        // A bar whose top rises clearly above the headline is "hooked" (ि on the left, ी on the right).
        var top = hy ?? all.Y;
        var span = all.Bottom - top;
        RectF Lower((int Index, IReadOnlyList<Point2> Points, RectF Box) c)
        {
            var lower = c.Points.Where(p => p.Y >= top - 0.02 * size).ToList();
            return lower.Count == 0 ? default : Box(lower);
        }
        bool IsBar((int Index, IReadOnlyList<Point2> Points, RectF Box) c)
        {
            var b = Lower(c);
            return b.Height >= 0.6 * span && b.Width <= 0.25 * b.Height;
        }
        bool Hooked((int Index, IReadOnlyList<Point2> Points, RectF Box) c) => hy is not null && c.Box.Y < hy - 0.06 * size;

        // Above marks lie entirely above the headline.
        foreach (var c in comps.Where(c => !roles.ContainsKey(c.Index)))
            if (hy is not null && c.Box.Bottom < hy.Value + 0.04 * size && !IsBar(c)) roles[c.Index] = ComponentRole.Above;

        // Matra bars: the right-most (left-most) bar standing clear of every other body component by a gap.
        // Whether it really is ा/ी/ि or the consonant's own stem (ग, ण…) is decided by the recognizer,
        // which compares both readings; here it is only the positional candidate.
        var bodyCandidates = comps.Where(c => !roles.ContainsKey(c.Index)).ToList();
        if (hy is not null && bodyCandidates.Count >= 2)
        {
            var gap = 0.06 * size;
            var bars = bodyCandidates.Where(IsBar).ToList();
            var right = bars.OrderByDescending(b => Lower(b).X).FirstOrDefault();
            if (right.Points is not null)
            {
                var others = bodyCandidates.Where(c => c.Index != right.Index).ToList();
                if (others.Count > 0 && Lower(right).X > others.Max(o => o.Box.Right) + gap - (Hooked(right) ? 0 : 0))
                    roles[right.Index] = Hooked(right) ? ComponentRole.HookedBarRight : ComponentRole.BarRight;
            }
            var left = bars.Where(b => !roles.ContainsKey(b.Index)).OrderBy(b => Lower(b).X).FirstOrDefault();
            if (left.Points is not null && Hooked(left))
            {
                var others = bodyCandidates.Where(c => c.Index != left.Index && !roles.ContainsKey(c.Index)).ToList();
                if (others.Count > 0 && Lower(left).Right < others.Min(o => o.Box.X) + gap)
                    roles[left.Index] = ComponentRole.HookedBarLeft;
            }
        }

        var core = comps.Where(c => !roles.ContainsKey(c.Index)).ToList();
        var body = core.Count > 0 ? Box(core.SelectMany(c => c.Points).ToList()) : all;
        foreach (var c in core)
            roles[c.Index] = hy is not null && c.Box.Y > body.Y + 0.7 * body.Height && c.Box.Height < 0.4 * span && core.Count > 1
                ? ComponentRole.Below : ComponentRole.Body;
        // recompute body box without below components
        var bodyPts = comps.Where(c => roles[c.Index] == ComponentRole.Body).SelectMany(c => c.Points).ToList();
        if (bodyPts.Count > 0) body = Box(bodyPts);
        foreach (var c in comps.Where(c => roles[c.Index] == ComponentRole.Dot))
            if (c.Box.Y > body.Bottom - 0.05 * size) roles[c.Index] = ComponentRole.Below;

        var list = comps.Select(c => new DevanagariComponent(c.Index, c.Points, c.Box, roles[c.Index])).ToList();
        return new DevanagariLayout(hy, body, list);
    }

    public static RectF Box(IReadOnlyList<Point2> pts)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        foreach (var p in pts) { minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y); }
        return pts.Count == 0 ? default : new RectF(minX, minY, maxX - minX, maxY - minY);
    }

    /// <summary>Headline evidence: letters with a शिरोरेखा expect one, digits do not.</summary>
    public IReadOnlyDictionary<string, double> Score(RecognitionInput input, IReadOnlyList<RecognitionCandidate> candidates)
    {
        var layout = Analyze(input.Strokes.SelectMany(s => s.Segments()).ToList());
        var result = new Dictionary<string, double>();
        foreach (var c in candidates)
        {
            var isDigit = c.SymbolId.StartsWith("deva.digit.", StringComparison.Ordinal);
            result[c.SymbolId] = isDigit ? (layout.HasHeadline ? 0.3 : 1.0) : (layout.HasHeadline ? 1.0 : 0.55);
        }
        return result;
    }
}
