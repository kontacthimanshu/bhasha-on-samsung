using AirLearning.Languages.Hindi;
using static AirLearning.Recognition.Tests.Hindi.HindiTestSupport;

namespace AirLearning.Recognition.Tests.Hindi;

public class DevanagariStructuralRuleTests
{
    [Fact]
    public void Shirorekha_IsDetected_AsTheTopHorizontalComponent()
    {
        var layout = DevanagariStructuralRules.Analyze(Segments(Base("ka")));
        Assert.True(layout.HasHeadline);
        Assert.Equal(0.15, layout.HeadlineY!.Value, 2);
        Assert.Single(layout.WithRole(ComponentRole.Headline));
    }

    [Fact]
    public void Digits_HaveNoHeadline()
    {
        Assert.False(DevanagariStructuralRules.Analyze(Segments(Base("digit.5"))).HasHeadline);
    }

    [Theory]
    [InlineData("aa", ComponentRole.BarRight)]
    [InlineData("i", ComponentRole.HookedBarLeft)]
    [InlineData("ii", ComponentRole.HookedBarRight)]
    [InlineData("e", ComponentRole.Above)]
    [InlineData("u", ComponentRole.Below)]
    public void MatraComponents_AreClassifiedByPosition(string matra, ComponentRole expected)
    {
        var layout = DevanagariStructuralRules.Analyze(Segments(With("ka", matra)));
        Assert.Contains(layout.Components, c => c.Role == expected);
    }

    [Fact]
    public void ComponentWritingOrder_DoesNotChangeTheLayout()
    {
        foreach (var matra in new[] { "aa", "i", "e", "u" })
        {
            var a = DevanagariStructuralRules.Analyze(Segments(With("ma", matra)));
            var b = DevanagariStructuralRules.Analyze(Segments(With("ma", matra, marksFirst: true)));
            Assert.Equal(a.Components.Select(c => c.Role).OrderBy(r => r), b.Components.Select(c => c.Role).OrderBy(r => r));
        }
    }

    [Fact]
    public void AnusvaraDot_IsADotAboveTheHeadline()
    {
        var layout = DevanagariStructuralRules.Analyze(Segments(With("ka", null, "anusvara")));
        var dot = Assert.Single(layout.WithRole(ComponentRole.Dot));
        Assert.True(dot.Box.Bottom < layout.HeadlineY);
    }
}
