using GreekSwitch.Core.Text;

namespace GreekSwitch.Core.Tests.Text;

public class GreekTextTests
{
    [Theory]
    [InlineData("σασ", "σας")]
    [InlineData("ςορλδ", "σορλδ")]
    [InlineData("πράξεισ", "πράξεις")]
    [InlineData("ςας;", "σας;")]
    [InlineData("σ", "σ")]
    [InlineData("ΣΑΣ", "ΣΑΣ")]
    [InlineData("hello", "hello")]
    public void FixFinalSigma_uses_final_form_only_at_word_end(string input, string expected)
    {
        GreekText.FixFinalSigma(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("καλημέρα", "καλημερα")]
    [InlineData("Ϊ ϋ ΐ ΰ", "Ι υ ι υ")]
    [InlineData("hello", "hello")]
    public void StripDiacritics_removes_tonos_and_dialytika(string input, string expected)
    {
        GreekText.StripDiacritics(input).Should().Be(expected);
    }

    [Theory]
    [InlineData("στ'", true)]
    [InlineData("Απ'", true)]
    [InlineData("στ", false)]
    [InlineData("αλλ'", false)] // the same keys as all'
    [InlineData("ηελλο'", false)]
    public void IsElision_knows_words_cut_off_before_a_vowel(string text, bool expected)
    {
        GreekText.IsElision(text).Should().Be(expected);
    }

    [Theory]
    [InlineData("Βαση", true)]
    [InlineData("Βάση", false)]
    [InlineData("Για", false)]
    [InlineData("Ποιος", false)]
    [InlineData("Ποιοι", false)]
    [InlineData("Σαμαρια", true)]
    [InlineData("Και", false)]
    [InlineData("Που", false)]
    [InlineData("Τρεις", false)]
    public void LacksAccent_wants_an_accent_from_two_syllables_on(string text, bool expected)
    {
        GreekText.LacksAccent(text).Should().Be(expected);
    }

    [Theory]
    [InlineData("΅απ", true)]
    [InlineData("ΐ", false)]
    [InlineData("απ", false)]
    public void HasLooseAccent_finds_a_mark_that_did_not_combine(string text, bool expected)
    {
        GreekText.HasLooseAccent(text).Should().Be(expected);
    }

    [Fact]
    public void NormalizeForMatch_ignores_case_accents_and_final_sigma()
    {
        GreekText.NormalizeForMatch("Πράξεις").Should().Be(GreekText.NormalizeForMatch("πραξεισ"));
    }
}
