using System.Text.RegularExpressions;

namespace GhostEdit.Core.Text;

public sealed record ProtectedToken(string Placeholder, string OriginalText);

public sealed record ProtectedText(string Text, IReadOnlyList<ProtectedToken> Tokens)
{
    public bool HasTokens => Tokens.Count != 0;

    public bool TryRestore(string output, out string restored)
    {
        restored = output;
        var previousIndex = -1;
        foreach (var token in Tokens)
        {
            var count = CountOccurrences(output, token.Placeholder);
            var index = output.IndexOf(token.Placeholder, StringComparison.Ordinal);
            if (count != 1 || index <= previousIndex)
                return false;
            previousIndex = index;
        }
        foreach (var token in Tokens)
            restored = restored.Replace(token.Placeholder, token.OriginalText, StringComparison.Ordinal);
        return true;
    }

    private static int CountOccurrences(string value, string needle)
    {
        var count = 0;
        var offset = 0;
        while ((offset = value.IndexOf(needle, offset, StringComparison.Ordinal)) >= 0)
        {
            count++;
            offset += needle.Length;
        }
        return count;
    }
}

/// <summary>Protects formatting and identifiers that a grammar model must preserve exactly.</summary>
public static class TokenProtector
{
    private static readonly Regex TokenPattern = new(
        string.Join("|", new[]
        {
            @"`[^`\r\n]+`", // Inline code
            @"https?://[^\s<>()]+[^\s<>().,;:!?]", // URL
            @"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", // Email
            @"\\\\[^\s\\]+\\[^\s]+(?:\\[^\s\\]+)*", // UNC path
            @"(?<![A-Za-z0-9])[A-Za-z]:\\[^\s<>|?*""']+", // Windows drive path
            @"(?<!\w)/(?:[^\s/]+/)*[^\s/]+", // POSIX absolute path
            @"(?<!\w)(?:\.\.?/|~/)(?:[A-Za-z0-9._\-]+/)*[A-Za-z0-9._\-]+(?:\.[A-Za-z0-9._\-]+)?", // Relative path
            @":[A-Za-z0-9_+\-]+:", // Slack emoji code
            @"(?<![\w@])@<[^>\s]+>",
            @"(?<![\w@])<@[A-Za-z0-9][A-Za-z0-9._\-]*>",
            @"(?<![\w@])@[A-Za-z0-9](?:[A-Za-z0-9._\-]*[A-Za-z0-9_\-])?", // Mention
        }), RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static ProtectedText Protect(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var matches = TokenPattern.Matches(input).Cast<Match>().ToArray();
        if (matches.Length == 0)
            return new ProtectedText(input, Array.Empty<ProtectedToken>());

        var tokens = new List<ProtectedToken>(matches.Length);
        var result = new System.Text.StringBuilder(input.Length);
        var cursor = 0;
        foreach (var match in matches)
        {
            // Combined alternatives normally produce disjoint matches; keep this guard in case
            // the patterns are extended later.
            if (match.Index < cursor)
                continue;
            result.Append(input, cursor, match.Index - cursor);
            var placeholder = $"__GE_KEEP_{tokens.Count}_{Guid.NewGuid():N}__";
            while (input.Contains(placeholder, StringComparison.Ordinal))
                placeholder = $"__GE_KEEP_{tokens.Count}_{Guid.NewGuid():N}__";
            tokens.Add(new ProtectedToken(placeholder, match.Value));
            result.Append(placeholder);
            cursor = match.Index + match.Length;
        }
        result.Append(input, cursor, input.Length - cursor);
        return new ProtectedText(result.ToString(), tokens);
    }
}
