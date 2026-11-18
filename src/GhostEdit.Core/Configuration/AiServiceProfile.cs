namespace GhostEdit.Core.Configuration;

public sealed record AiServiceProfile
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Provider { get; init; } = "custom-openai";
    public string Name { get; init; } = "Custom OpenAI-compatible";
    public string Endpoint { get; init; } = "https://api.openai.com/v1/chat/completions";
    public string Model { get; init; } = "gpt-4o-mini";
    public string ProtectedApiKey { get; init; } = "";
    public string ExecutablePath { get; init; } = "";
    public bool Enabled { get; init; } = true;
}

public sealed record AiServiceDefinition(
    string Id,
    string Name,
    bool RequiresApiKey,
    bool UsesEndpoint,
    bool UsesExecutablePath,
    string DefaultEndpoint,
    string DefaultModel,
    string ModelSource,
    string? StaticModels = null)
{
    public bool SupportsApiKey => RequiresApiKey || Id is "custom-openai" or "magpie";
}

public static class AiServiceCatalog
{
    public static readonly IReadOnlyList<AiServiceDefinition> All =
    [
        new("openai", "OpenAI", true, true, false, "https://api.openai.com/v1/responses", "gpt-5.4-mini", "Static suggestions", "gpt-5.4-mini|gpt-5.4-nano|gpt-5.4|gpt-5.1|gpt-5-mini|gpt-5-nano|gpt-5|gpt-4.1-mini|gpt-4.1-nano|gpt-4o-mini|gpt-4o"),
        new("deepseek", "DeepSeek", true, true, false, "https://api.deepseek.com/v1/chat/completions", "deepseek-chat", "Live provider catalog"),
        new("groq", "Groq", true, true, false, "https://api.groq.com/openai/v1/chat/completions", "llama-3.3-70b-versatile", "Static suggestions", "llama-3.3-70b-versatile|llama-3.1-8b-instant|qwen/qwen-3-32b"),
        new("zhipu", "Zhipu AI", true, true, false, "https://open.bigmodel.cn/api/paas/v4/chat/completions", "glm-4.5-flash", "Live provider catalog"),
        new("kimi", "Kimi", true, true, false, "https://api.moonshot.cn/v1/chat/completions", "kimi-k2-turbo-preview", "Live provider catalog"),
        new("github-models", "GitHub Models", true, true, false, "https://models.github.ai/inference/chat/completions", "gpt-4.1", "Static suggestions", "gpt-4.1|gpt-4.1-mini|gpt-4.1-nano|gpt-4o|gpt-4o-mini|deepseek-v3-0324"),
        new("gemini", "Gemini", true, false, false, "", "gemini-2.5-flash", "Static suggestions", "gemini-2.5-flash|gemini-2.5-flash-lite|gemini-2.5-pro|gemini-2.0-flash|gemini-1.5-flash|gemini-1.5-pro"),
        new("openrouter", "OpenRouter", true, true, false, "https://openrouter.ai/api/v1/chat/completions", "openrouter/free", "Live provider catalog"),
        new("orcarouter", "OrcaRouter", true, true, false, "https://api.orcarouter.ai/v1/chat/completions", "orcarouter/free", "Live provider catalog"),
        new("magpie", "Magpie", false, true, false, "http://127.0.0.1:3425/v1/chat/completions", "", "Magpie gateway model catalog"),
        new("custom-openai", "Custom OpenAI-compatible", false, true, false, "http://localhost:1234/v1/chat/completions", "", "Manual model name"),
        new("claude-code", "Claude Code CLI", false, false, true, "", "sonnet", "CLI discovery on explicit request", "sonnet|haiku|opus"),
        new("codex", "Codex CLI", false, false, true, "", "", "CLI discovery on explicit request"),
        new("ollama", "External Ollama", false, true, false, "http://localhost:11434/v1/chat/completions", "llama3.2", "Refresh from running server"),
    ];

    public static AiServiceDefinition Get(string id) => All.FirstOrDefault(item => item.Id == id)
        ?? throw new ArgumentException($"Unsupported AI service: {id}", nameof(id));
}

public static class AiServiceProfileOperations
{
    public static List<AiServiceProfile> AddIndependent(IEnumerable<AiServiceProfile> profiles, AiServiceProfile added)
        => profiles.Append(added).ToList();

    public static string UpdateDefault(string currentDefaultId, IReadOnlyCollection<AiServiceProfile> profiles,
        string selectedProfileId, bool isChecked)
    {
        if (isChecked) return profiles.Any(profile => profile.Id == selectedProfileId) ? selectedProfileId : currentDefaultId;
        if (currentDefaultId != selectedProfileId) return currentDefaultId;
        return profiles.FirstOrDefault(profile => profile.Id != selectedProfileId)?.Id ?? "";
    }
}
