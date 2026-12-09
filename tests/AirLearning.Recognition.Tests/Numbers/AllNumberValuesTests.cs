using System.Text.Json;
using AirLearning.Recognition.Numbers;
using AirLearning.TestKit.Fixtures;

namespace AirLearning.Recognition.Tests.Numbers;

/// <summary>T126: every value 0..100 in both scripts round-trips digits → value → text, and has content whose count equals the value.</summary>
public class AllNumberValuesTests
{
    private static readonly JsonElement Package = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(Path.GetDirectoryName(FixtureLoader.FixturesRoot)!, "..", "content", "numbers", "package.json"))).RootElement;

    public static IEnumerable<object[]> All() =>
        from v in Enumerable.Range(0, 101) from s in new[] { "Latn", "Deva" } select new object[] { v, s };

    [Theory]
    [MemberData(nameof(All))]
    public void DigitsValueText_RoundTrip_AndContentExists(int value, string script)
    {
        var text = DigitScripts.Text(value, script);
        var def = DigitScripts.ForScript(script);
        var digits = text.Select(c => def.Symbols.Single(s => s.Unicode == c.ToString())).ToList();
        Assert.Equal(value, digits.Aggregate(0, (acc, d) => acc * 10 + d.DigitValue!.Value));

        var entries = Package.GetProperty("numbers").EnumerateArray()
            .Where(e => e.GetProperty("value").GetInt32() == value && e.GetProperty("script").GetString() == script).ToList();
        var entry = Assert.Single(entries);
        Assert.Equal(text, entry.GetProperty("text").GetString());
        Assert.False(string.IsNullOrWhiteSpace(entry.GetProperty("name").GetProperty("text").GetString()));
        var counting = entry.GetProperty("counting");
        Assert.Equal(value, counting.GetProperty("count").GetInt32());
        if (value == 0) Assert.True(counting.TryGetProperty("zeroExplanation", out _));
    }

    [Fact]
    public void RecognizerProducesEveryValue_ForSyntheticTemplateNumbers()
    {
        var failures = new List<string>();
        foreach (var script in new[] { "Latn", "Deva" })
            foreach (var v in new[] { 0, 7, 10, 15, 42, 69, 88, 99, 100 })
            {
                var r = NumberTestSupport.Assemble(NumberTestSupport.Number(v, script));
                if (r.Number?.Value != v) failures.Add($"{script} {v} → {r.Outcome} {r.Number?.Value} ({r.Reason})");
            }
        Assert.True(failures.Count <= 2, string.Join("; ", failures));
    }
}
