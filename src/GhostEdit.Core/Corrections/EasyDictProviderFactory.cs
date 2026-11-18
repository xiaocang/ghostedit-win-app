using System.Text;
using Easydict.TranslationService;
using Easydict.TranslationService.Models;
using Easydict.TranslationService.Services;
using Easydict.TranslationService.Services.AgentCli;
using GhostEdit.Core.Configuration;

namespace GhostEdit.Core.Corrections;

/// <summary>Creates the EasyDict correction services supported by GhostEdit.</summary>
public static class EasyDictProviderFactory
{
    public static ICorrectionProvider Create(HttpClient http, AiServiceProfile profile, string apiKey,
        CorrectionPromptOptions prompt, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(http);
        var definition = AiServiceCatalog.Get(profile.Provider);
        if (definition.RequiresApiKey && string.IsNullOrWhiteSpace(apiKey))
            throw new CorrectionException($"Add an API key for {definition.Name} in Settings.");
        if (string.IsNullOrWhiteSpace(profile.Model) && profile.Provider != "codex")
            throw new CorrectionException($"Choose a model for {definition.Name} in Settings.");

        if (profile.Provider == "custom-openai")
            return new EasyDictCustomOpenAiProvider(http, profile.Endpoint, apiKey, profile.Model, prompt, timeout);
        if (profile.Provider == "magpie")
            return new EasyDictCustomOpenAiProvider(http, profile.Endpoint, apiKey, profile.Model, prompt, timeout, "Magpie");

        IGrammarCorrectionService service = profile.Provider switch
        {
            "openai" => Configure(new OpenAIService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "deepseek" => Configure(new DeepSeekService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "groq" => Configure(new GroqService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "zhipu" => Configure(new ZhipuService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "kimi" => Configure(new KimiService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "github-models" => Configure(new GitHubModelsService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "gemini" => Configure(new GeminiService(http), s => s.Configure(apiKey, profile.Model)),
            "openrouter" => Configure(new OpenRouterService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "orcarouter" => Configure(new OrcaRouterService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "ollama" => Configure(new OllamaService(http), s => s.Configure(profile.Endpoint, profile.Model)),
            "claude-code" => Configure(new ClaudeCodeService(http), s => s.Configure(true, profile.Model, profile.ExecutablePath)),
            "codex" => Configure(new CodexCliService(http), s => s.Configure(true, profile.Model, executablePath: profile.ExecutablePath)),
            _ => throw new CorrectionException($"Unsupported AI service: {profile.Provider}")
        };
        return new EasyDictGrammarProvider(service, definition.Name, prompt, timeout);
    }

    private static T Configure<T>(T service, Action<T> configure) { configure(service); return service; }

    private sealed class EasyDictGrammarProvider(IGrammarCorrectionService service, string name,
        CorrectionPromptOptions prompt, TimeSpan timeout) : ICorrectionProvider
    {
        public string Name => name;

        public async Task<string> CorrectAsync(string text, CancellationToken cancellationToken)
        {
            var request = new GrammarCorrectionRequest
            {
                Text = text,
                IncludeExplanations = false,
                TimeoutMs = (int)Math.Clamp(timeout.TotalMilliseconds, 1_000, int.MaxValue),
                SystemPromptOverride = prompt.BuildSystemPrompt(),
                UserPromptOverride = text,
            };
            var output = new StringBuilder();
            await foreach (var chunk in service.CorrectGrammarStreamAsync(request, cancellationToken)
                               .WithCancellation(cancellationToken).ConfigureAwait(false)) output.Append(chunk);
            var raw = output.ToString();
            CorrectionResponseValidator.EnsureHasBody(raw);
            var parsed = GrammarCorrectionParser.Parse(raw, text, name, 0);
            if (string.IsNullOrWhiteSpace(parsed.CorrectedText)) throw new CorrectionException("The correction service returned no corrected text.");
            return parsed.CorrectedText;
        }
    }
}
