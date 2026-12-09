namespace AirLearning.Languages.Hindi;

/// <summary>
/// Logical Devanagari components → correct Unicode (T119, FR-047, FR-057):
/// - dependent vowel signs (matras) always follow their consonant in memory, including ि (U+093F),
///   which is drawn to the LEFT of the consonant (the renderer reorders it, never the data);
/// - conjuncts are consonant + virama (U+094D) + consonant;
/// - nasalization and visarga signs (ं ँ ः) come after the syllable's vowel sign.
/// The result is a string of any length; nothing is truncated to one code point.
/// </summary>
public static class DevanagariComposer
{
    public const char Virama = '\u094D';

    /// <summary>Composes one syllable: base (consonant, conjunct or independent vowel), optional matra, optional sign.</summary>
    public static string Syllable(string baseText, string? matra = null, string? sign = null)
    {
        if (string.IsNullOrEmpty(baseText)) throw new ArgumentException("A syllable needs a base.", nameof(baseText));
        if (matra is not null && !IsDependentVowelSign(matra)) throw new ArgumentException($"'{matra}' is not a dependent vowel sign.", nameof(matra));
        if (sign is not null && !(sign is "\u0902" or "\u0901" or "\u0903")) throw new ArgumentException($"'{sign}' is not ं, ँ or ः.", nameof(sign));
        return baseText + (matra ?? "") + (sign ?? "");
    }

    /// <summary>C1 + ् + C2 (+ more), e.g. क्ष = क ् ष.</summary>
    public static string Conjunct(params string[] consonants)
    {
        if (consonants.Length < 2) throw new ArgumentException("A conjunct needs at least two consonants.");
        return string.Join(Virama.ToString(), consonants);
    }

    public static bool IsDependentVowelSign(string s) => s.Length == 1 && s[0] is >= '\u093E' and <= '\u094C';

    /// <summary>Whether a matra is DRAWN before the consonant (only ि in Hindi); storage order is unaffected.</summary>
    public static bool IsPreBase(string matra) => matra == "\u093F";
}
