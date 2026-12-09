using System.Reflection;
using AirLearning.Recognition.Contracts;

namespace AirLearning.Recognition.Tests;

/// <summary>FR-045 / §4.5: recognition can never see the lesson's expected answer.</summary>
public class NoLessonAnswerLeakTests
{
    private static readonly string[] Forbidden = { "expected", "target", "answer", "lesson", "prompt", "goal" };

    private static bool Leaky(string name) => Forbidden.Any(f => name.Contains(f, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void RecognizerApis_HaveNoExpectedAnswerMember()
    {
        var asm = typeof(IRecognizer).Assembly;
        var types = asm.GetTypes().Where(t => typeof(IRecognizer).IsAssignableFrom(t) || t == typeof(RecognitionInput) || typeof(INumberAssembler).IsAssignableFrom(t)).ToList();
        Assert.Contains(typeof(FusionRecognizer), types);
        foreach (var t in types)
        {
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance)) Assert.False(Leaky(p.Name), $"{t.Name}.{p.Name}");
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                foreach (var prm in m.GetParameters()) Assert.False(Leaky(prm.Name!), $"{t.Name}.{m.Name}({prm.Name})");
        }
        foreach (var c in typeof(RecognitionInput).GetConstructors())
            Assert.DoesNotContain(c.GetParameters(), p => Leaky(p.Name!));
    }

    [Fact]
    public void AGuidedTargetOfT_FedAnH_NeverProducesT()
    {
        // The "lesson" asks for T. The learner writes H. The recognizer has no way to know about T.
        const string lessonTarget = "t.T";
        var r = SyntheticGlyphs.Recognize(SyntheticGlyphs.Variant("t.H", 0.9));
        Assert.False(r.Outcome == RecognitionOutcome.Accepted && r.Character!.SymbolId == lessonTarget);
        Assert.True(r.Outcome != RecognitionOutcome.Accepted || r.Character!.SymbolId == "t.H");
    }
}
