using GreekSwitch.Core;
using GreekSwitch.Evaluation.Support;

namespace GreekSwitch.Evaluation;

/// <summary>
/// Long sentences with the language or the layout changing between words. Three typists:
/// one switches the layout for every word that needs it (nothing may change), one never switches
/// at all, and one presses the layout hotkey between random words, so any word can start wrong.
/// Layout switches made by corrections apply to the following words, as in the real app.
/// </summary>
public static class MixedSentences
{
    /// <summary>Single-language sentences are joined up to at least this many words.</summary>
    private const int LongSentence = 20;

    /// <summary>Chance that the random typist presses the hotkey before a word.</summary>
    private const double SwitchChance = 0.25;

    private static readonly (string Name, string File)[] Mixed =
    [
        ("Mixed sentences", "sentences.mixed.tsv"),
        ("Office sentences", "sentences.office.tsv"),
    ];

    public static IEnumerable<Tally> Run(ILanguageData data)
    {
        foreach (var (name, file) in Mixed)
        {
            var sentences = EvaluationData.Sentences(file).Select(s => s.Text).ToList();

            var careful = new Tally($"{name}, layout switched for each language: words typed correctly", "wrongly changed");
            foreach (var text in sentences)
            {
                Type(data, text, Typist.InferLayout(text.Split(' ')[0]), (layout, word) => layout != Typist.InferLayout(word), null, careful);
            }

            yield return careful;

            foreach (var start in new[] { Lang.Greek, Lang.English })
            {
                foreach (var tally in Both($"{name}, never switched, {start.Code()} layout at the start", sentences, data, _ => start, _ => false))
                {
                    yield return tally;
                }
            }

            foreach (var tally in RandomSwitches(name, sentences, data))
            {
                yield return tally;
            }
        }

        foreach (var lang in new[] { Lang.Greek, Lang.English })
        {
            var name = lang == Lang.Greek ? "Long Greek sentences" : "Long English sentences";
            foreach (var tally in RandomSwitches(name, Joined(EvaluationData.Sentences(lang).Select(s => s.Text)), data))
            {
                yield return tally;
            }
        }
    }

    private static IEnumerable<Tally> RandomSwitches(string name, IReadOnlyList<string> sentences, ILanguageData data) =>
        Both($"{name}, layout switched at random", sentences, data,
            random => random.Next(2) == 0 ? Lang.Greek : Lang.English,
            random => random.NextDouble() < SwitchChance);

    private static IEnumerable<Tally> Both(
        string scenario, IReadOnlyList<string> sentences, ILanguageData data, Func<Random, Lang> start, Func<Random, bool> pressHotkey)
    {
        var corrected = new Tally($"{scenario}: words typed in the wrong layout", "corrected");
        var changed = new Tally($"{scenario}: words typed correctly", "wrongly changed");
        for (var i = 0; i < sentences.Count; i++)
        {
            var random = new Random(i); // the same keys on every run
            Type(data, sentences[i], start(random), (_, _) => pressHotkey(random), corrected, changed);
        }

        return [corrected, changed];
    }

    private static void Type(
        ILanguageData data, string text, Lang start, Func<Lang, string, bool> pressHotkey, Tally? corrected, Tally changed)
    {
        var sim = new TypingSimulator(data).SetActiveLayout(start);
        var typed = new List<(string Word, bool WrongLayout)>();
        foreach (var token in text.Split(' '))
        {
            if (pressHotkey(sim.ActiveLayout, token))
            {
                sim.SwitchLayoutWithHotkey();
            }

            typed.AddRange(sim.TypeIntended(token + " ", Typist.InferLayout(token)));
        }

        var result = sim.Screen.Split(TypingSimulator.DelimiterChars.ToCharArray(), StringSplitOptions.RemoveEmptyEntries);
        if (result.Length != typed.Count)
        {
            throw new InvalidOperationException($"{typed.Count} words typed, {result.Length} on screen: \"{sim.Screen}\"");
        }

        for (var i = 0; i < typed.Count; i++)
        {
            var (word, wrong) = typed[i];
            var ok = result[i] == word;
            if (!wrong)
            {
                changed.Add(1, !ok, ok ? null : $"{word}→{result[i]}");
            }
            else
            {
                corrected?.Add(1, ok, ok ? null : $"{word}≠{result[i]}");
            }
        }
    }

    private static List<string> Joined(IEnumerable<string> sentences)
    {
        var result = new List<string>();
        var current = "";
        foreach (var sentence in sentences)
        {
            current = current.Length == 0 ? sentence : $"{current} {sentence}";
            if (current.Split(' ').Length >= LongSentence)
            {
                result.Add(current);
                current = "";
            }
        }

        return result;
    }
}
