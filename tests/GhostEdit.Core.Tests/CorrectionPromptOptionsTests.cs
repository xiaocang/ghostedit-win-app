using GhostEdit.Core.Corrections;

namespace GhostEdit.Core.Tests;

public sealed class CorrectionPromptOptionsTests
{
    [Fact]
    public void BuildSystemPrompt_AutoKeepsSourceLanguageAndTone()
    {
        var prompt = new CorrectionPromptOptions().BuildSystemPrompt();

        Assert.Contains("Keep the input language. Do not translate.", prompt, StringComparison.Ordinal);
        Assert.Contains("Keep the tone natural to the writer.", prompt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("casual", "casual, friendly, conversational tone")]
    [InlineData("professional", "polished, professional tone")]
    [InlineData("academic", "formal academic tone")]
    [InlineData("slack", "concise, upbeat Slack-message tone")]
    public void BuildSystemPrompt_AppliesSelectedTone(string tone, string expectedText)
    {
        var prompt = new CorrectionPromptOptions("auto", tone).BuildSystemPrompt();

        Assert.Contains(expectedText, prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildSystemPrompt_AddsTrimmedCustomPromptWithoutDroppingBaseRules()
    {
        var prompt = new CorrectionPromptOptions("ja", "default", "  Preserve our product name.  ").BuildSystemPrompt();

        Assert.Contains("Translate the text into Japanese", prompt, StringComparison.Ordinal);
        Assert.Contains("Additional user instructions", prompt, StringComparison.Ordinal);
        Assert.Contains("Preserve our product name.", prompt, StringComparison.Ordinal);
        Assert.Contains("preserving meaning", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("  Preserve our product name.  ", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildSystemPrompt_ProtectsGeKeepPlaceholdersExactly()
    {
        var prompt = new CorrectionPromptOptions().BuildSystemPrompt();

        Assert.Contains("__GE_KEEP_...__", prompt, StringComparison.Ordinal);
        Assert.Contains("Preserve every placeholder exactly as written", prompt, StringComparison.Ordinal);
        Assert.Contains("Do not alter, split, remove, duplicate, or reorder placeholders", prompt, StringComparison.Ordinal);
    }
}
