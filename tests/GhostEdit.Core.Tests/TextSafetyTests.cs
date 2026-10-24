using GhostEdit.Core.Text;

namespace GhostEdit.Core.Tests;

public sealed class TextSafetyTests
{
    [Fact]
    public void TokenProtector_RestoresUrlsEmailWindowsPathsCodeMentionsAndEmoji()
    {
        const string original = "Please review https://example.com/a, email dev@example.com, keep C:\\Users\\陈\\notes.txt and `int x = 1`, ping @alice :sparkles:.";
        var protectedText = TokenProtector.Protect(original);

        Assert.True(protectedText.HasTokens);
        Assert.Contains("https://example.com/a", protectedText.Tokens.Select(t => t.OriginalText));
        Assert.Contains("dev@example.com", protectedText.Tokens.Select(t => t.OriginalText));
        Assert.Contains("C:\\Users\\陈\\notes.txt", protectedText.Tokens.Select(t => t.OriginalText));
        Assert.Contains("`int x = 1`", protectedText.Tokens.Select(t => t.OriginalText));
        Assert.Contains("@alice", protectedText.Tokens.Select(t => t.OriginalText));
        Assert.Contains(":sparkles:", protectedText.Tokens.Select(t => t.OriginalText));

        var modelOutput = protectedText.Text.Replace("Please review", "Could you review", StringComparison.Ordinal);
        Assert.True(protectedText.TryRestore(modelOutput, out var restored));
        Assert.Equal("Could you review https://example.com/a, email dev@example.com, keep C:\\Users\\陈\\notes.txt and `int x = 1`, ping @alice :sparkles:.", restored);
    }

    [Fact]
    public void TokenProtector_RejectsMissingDuplicatedAndReorderedPlaceholders()
    {
        var protectedText = TokenProtector.Protect("Use https://example.com then C:\\work\\draft.txt");
        Assert.Equal(2, protectedText.Tokens.Count);

        Assert.False(protectedText.TryRestore(
            protectedText.Text.Replace(protectedText.Tokens[0].Placeholder, "", StringComparison.Ordinal), out _));
        Assert.False(protectedText.TryRestore(
            protectedText.Text + " " + protectedText.Tokens[0].Placeholder, out _));

        var first = protectedText.Tokens[0].Placeholder;
        var second = protectedText.Tokens[1].Placeholder;
        var temporary = "__TEMP_ORDER_TEST__";
        var reordered = protectedText.Text.Replace(first, temporary, StringComparison.Ordinal)
            .Replace(second, first, StringComparison.Ordinal)
            .Replace(temporary, second, StringComparison.Ordinal);
        Assert.False(protectedText.TryRestore(reordered, out _));
    }

    [Fact]
    public void TextDiff_ReconstructsBothSidesWithoutSplittingUnicodeTextElements()
    {
        const string original = "猫 café e\u0301 👩‍💻";
        const string corrected = "猫 cafés e\u0301 🚀";

        var diff = TextDiff.Create(original, corrected);
        var oldSide = string.Concat(diff.Where(s => s.Kind != DiffKind.Insertion).Select(s => s.Text));
        var newSide = string.Concat(diff.Where(s => s.Kind != DiffKind.Deletion).Select(s => s.Text));

        Assert.Equal(original, oldSide);
        Assert.Equal(corrected, newSide);
        Assert.Contains(diff, s => s.Kind == DiffKind.Deletion);
        Assert.Contains(diff, s => s.Kind == DiffKind.Insertion);
    }
}
