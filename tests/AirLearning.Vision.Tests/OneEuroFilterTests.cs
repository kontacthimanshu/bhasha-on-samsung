using AirLearning.Core.Filtering;
using AirLearning.Core.Primitives;

namespace AirLearning.Vision.Tests;

/// <summary>T062.</summary>
public class OneEuroFilterTests
{
    private static MonotonicTimestamp T(int i, double hz = 30) => new((long)(i * 1_000_000 / hz));

    [Fact]
    public void StaticInput_JitterIsReduced()
    {
        var rng = new Random(7);
        var f = OneEuroFilter.ForCanvas();
        double rawVar = 0, outVar = 0;
        for (var i = 0; i < 300; i++)
        {
            var noise = new Point2((rng.NextDouble() - 0.5) * 0.01, (rng.NextDouble() - 0.5) * 0.01);
            var p = f.Filter(new Point2(0.5, 0.5) + noise, T(i));
            if (i < 30) continue;
            rawVar += noise.X * noise.X + noise.Y * noise.Y;
            outVar += Math.Pow(p.X - 0.5, 2) + Math.Pow(p.Y - 0.5, 2);
        }
        Assert.True(outVar < rawVar * 0.25, $"filtered variance {outVar} should be well below raw {rawVar}");
    }

    [Fact]
    public void FastDirectionChange_IsPreservedWithinTolerance()
    {
        // "V": down-right then up-right at ~1 canvas unit/s.
        var f = OneEuroFilter.ForCanvas();
        var corner = new Point2(0.5, 0.8);
        var minDist = double.MaxValue;
        for (var i = 0; i <= 40; i++)
        {
            var u = i / 40.0;
            var p = u <= 0.5 ? new Point2(0.2 + 0.6 * u, 0.2 + 1.2 * u) : new Point2(0.2 + 0.6 * u, 0.8 - 1.2 * (u - 0.5));
            var q = f.Filter(p, T(i));
            minDist = Math.Min(minDist, q.DistanceTo(corner));
        }
        Assert.True(minDist < 0.05, $"corner smoothed away: closest filtered point {minDist:0.000} from the corner");
    }

    [Fact]
    public void Output_IsDeterministic_AndResetStartsFresh()
    {
        Point2[] Run()
        {
            var f = OneEuroFilter.ForCanvas();
            return Enumerable.Range(0, 50).Select(i => f.Filter(new Point2(Math.Sin(i * 0.2), Math.Cos(i * 0.3)), T(i))).ToArray();
        }
        Assert.Equal(Run(), Run());
        var g = OneEuroFilter.ForCanvas();
        g.Filter(new Point2(0, 0), T(0));
        g.Reset();
        Assert.Equal(new Point2(0.9, 0.9), g.Filter(new Point2(0.9, 0.9), T(1)));
    }
}
