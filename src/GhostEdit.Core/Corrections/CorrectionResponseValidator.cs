namespace GhostEdit.Core.Corrections;

internal static class CorrectionResponseValidator
{
    private const string OpenTag = "[CORRECTED]";
    private const string CloseTag = "[/CORRECTED]";

    public static void EnsureHasBody(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) throw new CorrectionException("The correction service returned an empty response.");
        var trimmed = raw.Trim();
        if (trimmed == "---" || (trimmed.StartsWith("---", StringComparison.Ordinal) && trimmed.Length > 3 &&
                                  char.IsWhiteSpace(trimmed[3]) && string.IsNullOrWhiteSpace(trimmed[3..])))
            throw new CorrectionException("The correction service returned no corrected text.");
        var open = raw.IndexOf(OpenTag, StringComparison.OrdinalIgnoreCase);
        var close = raw.IndexOf(CloseTag, StringComparison.OrdinalIgnoreCase);
        if ((open >= 0 || close >= 0) && (open < 0 || close < open + OpenTag.Length ||
                                          string.IsNullOrWhiteSpace(raw[(open + OpenTag.Length)..close])))
            throw new CorrectionException("The correction service returned no corrected text.");
    }
}
