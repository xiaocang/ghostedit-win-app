using Easydict.TranslationService.Services;
using Easydict.TranslationService.Services.ModelCatalog;
using Easydict.TranslationService.Services.AgentCli;
using GhostEdit.Core.Configuration;

namespace GhostEdit.Core.Corrections;

public static class EasyDictModelCatalog
{
    public static async Task<IReadOnlyList<string>> FetchAsync(HttpClient http, AiServiceProfile profile, string apiKey,
        CancellationToken cancellationToken = default)
    {
        IModelCatalogProvider? catalog = profile.Provider switch
        {
            "deepseek" => Configure(new DeepSeekService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "zhipu" => Configure(new ZhipuService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "kimi" => Configure(new KimiService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "openrouter" => Configure(new OpenRouterService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            "orcarouter" => Configure(new OrcaRouterService(http), s => s.Configure(apiKey, profile.Endpoint, profile.Model)),
            _ => null,
        };
        if (catalog is not null)
            return (await catalog.FetchModelsAsync(cancellationToken).ConfigureAwait(false)).Select(m => m.Id).ToArray();

        if (profile.Provider == "codex")
            return await Configure(new CodexCliService(http), s => s.Configure(true, profile.Model, executablePath: profile.ExecutablePath))
                .DiscoverModelsAsync(cancellationToken).ConfigureAwait(false);

        if (profile.Provider == "claude-code")
            return await Configure(new ClaudeCodeService(http), s => s.Configure(true, profile.Model, profile.ExecutablePath))
                .DiscoverModelsAsync(cancellationToken).ConfigureAwait(false);

        if (profile.Provider == "ollama")
        {
            var service = new OllamaService(http);
            service.Configure(profile.Endpoint, profile.Model);
            await service.RefreshLocalModelsAsync(cancellationToken).ConfigureAwait(false);
            return service.AvailableModels;
        }
        return AiServiceCatalog.Get(profile.Provider).StaticModels?.Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [];
    }

    private static T Configure<T>(T service, Action<T> configure) { configure(service); return service; }
}
