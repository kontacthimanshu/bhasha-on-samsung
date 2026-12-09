using static AirLearning.Education.Tests.ContentTestSupport;

namespace AirLearning.Education.Tests;

/// <summary>T170 guard: shipped phrases stay supportive. No shaming words in English or Hindi (FR-092).</summary>
public class PhraseToneTests
{
    private static readonly string[] Shaming = { "wrong", "bad", "stupid", "fail", "no!", "incorrect", "mistake", "गलत", "बुरा", "बेवकूफ", "फेल" };

    [Theory]
    [InlineData("en")]
    [InlineData("hi")]
    [InlineData("numbers")]
    public void Phrases_AreSupportive(string pkg)
    {
        var p = Validator.ValidateDirectory(ContentDir(pkg)).Package!;
        Assert.NotEmpty(p.Phrases);
        foreach (var phrase in p.Phrases)
            Assert.DoesNotContain(Shaming, w => phrase.Text.Contains(w, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("hi")]
    public void RetryAndEncouragementPhrases_Exist(string lang)
    {
        var p = Validator.ValidateDirectory(ContentDir(lang)).Package!;
        foreach (var id in new[] { "try-again", "not-sure", "well-done", "keep-going", "almost", "start-hint", "hand-lost" })
            Assert.NotNull(p.Phrase($"{lang}.{id}"));
    }
}
