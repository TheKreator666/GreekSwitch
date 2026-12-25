using GreekSwitch.Core;
using GreekSwitch.Evaluation.Support;

namespace GreekSwitch.Evaluation;

/// <summary>Types the sentences of Data/typing.tsv; each must come out exactly as intended.</summary>
[Collection(EvaluationGroup.Name)]
public class LongTypingTests(EvaluationData data)
{
    public static TheoryData<string, string, string> Cases()
    {
        var cases = new TheoryData<string, string, string>();
        foreach (var line in EvaluationData.Lines("typing.tsv"))
        {
            var cols = line.Split('\t');
            cases.Add(cols[0], cols[1], cols[2]);
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Sentence_comes_out_as_intended(string start, string text, string note)
    {
        var sim = new TypingSimulator(data).SetActiveLayout(start == "GR" ? Lang.Greek : Lang.English);
        foreach (var token in text.Split(' '))
        {
            if (token.StartsWith('|'))
            {
                sim.SwitchLayoutWithHotkey();
            }

            var word = token.TrimStart('|');
            sim.TypeIntended(word + " ", Typist.InferLayout(word));
        }

        sim.Pause().Screen.Should().Be(text.Replace("|", "", StringComparison.Ordinal) + " ", note);
    }
}
