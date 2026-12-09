using AirLearning.Education.Feedback;

namespace AirLearning.Education.Tests;

public class CountingPlannerTests
{
    public static IEnumerable<object[]> Values() => Enumerable.Range(0, 101).Select(v => new object[] { v });

    [Theory]
    [MemberData(nameof(Values))]
    public void Count_Groups_AndPlaceValue_MatchTheValue(int value)
    {
        var p = CountingPlanner.Plan(value);
        Assert.Equal(value, p.ObjectCount);
        Assert.All(p.Groups, g => Assert.InRange(g, 1, 10));
        Assert.Equal(value, p.Groups.Sum());
        Assert.Equal(value, p.Tens * 10 + p.Ones);
    }

    [Fact]
    public void Zero_HasNoObjects()
    {
        var p = CountingPlanner.Plan(0);
        Assert.True(p.IsZero);
        Assert.Empty(p.Groups);
    }

    [Fact]
    public void ThirtySeven_IsThreeTensAndSevenOnes()
    {
        var p = CountingPlanner.Plan(37);
        Assert.Equal((3, 7), (p.Tens, p.Ones));
        Assert.Equal(new[] { 10, 10, 10, 7 }, p.Groups);
    }
}
