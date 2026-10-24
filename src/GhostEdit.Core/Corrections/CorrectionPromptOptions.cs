namespace GhostEdit.Core.Corrections;

public sealed record CorrectionPromptOptions(
    string TargetLanguage = "auto",
    string TonePreset = "default",
    string? CustomPrompt = null)
{
    public string BuildSystemPrompt()
    {
        var instructions = new List<string>
        {
            "You are a writing correction assistant. Correct grammar, spelling, and punctuation while preserving meaning, intent, point of view, paragraph order, and line breaks.",
            "Protected-token rule: the input may contain placeholders such as __GE_KEEP_...__ for URLs, email addresses, mentions, emoji codes, paths, or inline code. Preserve every placeholder exactly as written, including spelling, case, underscores, and punctuation. Do not alter, split, remove, duplicate, or reorder placeholders. Return placeholders unchanged so the application can restore the protected text.",
        };

        var language = TargetLanguage.Trim();
        if (string.IsNullOrWhiteSpace(language) || language.Equals("auto", StringComparison.OrdinalIgnoreCase))
            instructions.Add("Keep the input language. Do not translate.");
        else
            instructions.Add($"Translate the text into {LanguageName(language)} while correcting it. If the text is already in {LanguageName(language)}, correct it without translating.");

        var tone = TonePreset.Trim().ToLowerInvariant() switch
        {
            "casual" => "Use a casual, friendly, conversational tone. Keep it natural and relaxed.",
            "professional" => "Use a polished, professional tone suitable for business communication. Be concise and direct.",
            "academic" => "Use a formal academic tone with precise language. Maintain objectivity and clarity.",
            "slack" => "Use a concise, upbeat Slack-message tone with short sentences.",
            _ => "Keep the tone natural to the writer.",
        };
        instructions.Add(tone);

        var customPrompt = CustomPrompt?.Trim();
        if (!string.IsNullOrWhiteSpace(customPrompt))
            instructions.Add($"Additional user instructions (apply when consistent with preserving the text's meaning and requested language):\n{customPrompt}");

        instructions.Add("Return only the final corrected text. Do not add labels, commentary, or formatting. If no changes are needed, return the input unchanged.");
        return string.Join("\n\n", instructions);
    }

    private static string LanguageName(string code) => code.ToLowerInvariant() switch
    {
        "en" => "English", "es" => "Spanish", "fr" => "French", "de" => "German",
        "it" => "Italian", "pt" => "Portuguese", "nl" => "Dutch", "ja" => "Japanese",
        "ko" => "Korean", "zh" or "zh-cn" => "Simplified Chinese", "zh-tw" => "Traditional Chinese",
        "ar" => "Arabic", "hi" => "Hindi", "ru" => "Russian", "pl" => "Polish",
        "sv" => "Swedish", "da" => "Danish", "no" => "Norwegian", "fi" => "Finnish",
        "tr" => "Turkish", "th" => "Thai", "vi" => "Vietnamese", "id" => "Indonesian",
        "ms" => "Malay", "uk" => "Ukrainian", "cs" => "Czech", "ro" => "Romanian",
        "hu" => "Hungarian", "el" => "Greek", "he" => "Hebrew", "bn" => "Bengali",
        "fa" => "Persian", "ta" => "Tamil", "te" => "Telugu", "ur" => "Urdu", "tl" => "Filipino",
        _ => code,
    };
}
