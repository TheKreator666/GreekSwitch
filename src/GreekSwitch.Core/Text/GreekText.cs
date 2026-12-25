using System.Globalization;
using System.Text;

namespace GreekSwitch.Core.Text;

/// <summary>Pure helpers for normalising Greek text.</summary>
public static class GreekText
{
    public static bool IsGreekLetter(char c) => c is >= 'Ά' and <= 'ώ' && char.IsLetter(c);

    /// <summary>
    /// Uses ς for a lowercase sigma at the end of a word and σ everywhere else, which is what a
    /// Greek typist means whichever of the two keys they hit.
    /// </summary>
    public static string FixFinalSigma(string text)
    {
        if (text.IndexOfAny(['σ', 'ς']) < 0)
        {
            return text;
        }

        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is not ('σ' or 'ς'))
            {
                continue;
            }

            var nextIsLetter = i + 1 < chars.Length && char.IsLetter(chars[i + 1]);
            var prevIsLetter = i > 0 && char.IsLetter(chars[i - 1]);
            chars[i] = !nextIsLetter && prevIsLetter ? 'ς' : 'σ';
        }

        return new string(chars);
    }

    /// <summary>
    /// True if ς appears before another letter ("ςασ"). Written Greek only has ς at the end of a
    /// word, so such a reading comes from English typed in the Greek layout (W is the ς key) and
    /// is evidence against Greek; normalising it to σ would hide that.
    /// </summary>
    public static bool HasMisplacedFinalSigma(string text)
    {
        for (var i = text.IndexOf('ς', StringComparison.Ordinal); i >= 0 && i < text.Length - 1; i = text.IndexOf('ς', i + 1))
        {
            if (char.IsLetter(text[i + 1]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// True for a word cut off before a vowel: στ' αλήθεια, απ' όλα. Only the forms whose keys
    /// aren't an English word in quotes (αλλ' is also all').
    /// </summary>
    public static bool IsElision(string text) =>
        text.Length > 1 && text[^1] is '\'' or '’'
        && StripDiacritics(text[..^1]).ToLowerInvariant() is "στ" or "απ" or "αφ" or "εφ" or "επ" or "υπ" or "κατ" or "καθ" or "παρ" or "δι" or "γι";

    /// <summary>True if an accent mark stands alone before a letter ("΅απ"): it couldn't combine, so this isn't Greek.</summary>
    public static bool HasLooseAccent(string text)
    {
        for (var i = 1; i < text.Length; i++)
        {
            if (text[i - 1] is '΅' or '΄' or '¨' && char.IsLetter(text[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True for a word with two or more syllables and no accent; Greek always writes one there.</summary>
    public static bool LacksAccent(string text)
    {
        if (StripDiacritics(text) != text)
        {
            return false;
        }

        var syllables = 0;
        var lower = text.ToLowerInvariant();
        for (var i = 0; i < lower.Length; i++)
        {
            if (!IsVowel(lower[i]))
            {
                continue;
            }

            syllables++;
            var start = i;
            if (i + 1 < lower.Length && lower.AsSpan(i, 2) is "αι" or "ει" or "οι" or "υι" or "ου" or "αυ" or "ευ" or "ηυ")
            {
                i++; // one sound
            }

            // An i sound glides into the next vowel: για, μια, ποιος, γεια, δυο are one syllable.
            if (i + 1 < lower.Length && IsVowel(lower[i + 1]) && lower[start..(i + 1)] is "ι" or "ει" or "οι" or "υ")
            {
                i += i + 2 < lower.Length && lower.AsSpan(i + 1, 2) is "αι" or "ει" or "οι" or "ου" ? 2 : 1;
            }
        }

        return syllables >= 2;

        static bool IsVowel(char c) => c is 'α' or 'ε' or 'η' or 'ι' or 'ο' or 'υ' or 'ω';
    }

    /// <summary>Removes tonos and dialytika (ά → α, ϊ → ι, ΰ → υ). Other characters are untouched.</summary>
    public static string StripDiacritics(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(c);
            }
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>Accent-, case- and sigma-insensitive key: lowercase, no diacritics, ς → σ.</summary>
    public static string NormalizeForMatch(string text) =>
        StripDiacritics(text).ToLowerInvariant().Replace('ς', 'σ');
}
