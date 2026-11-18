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

        if (profile.Provider == "magpie")
        {
            var endpoint = GetMagpieModelsEndpoint(profile.Endpoint);
            return (await OpenAiCompatibleModelCatalog.FetchAsync(http, endpoint, apiKey, cancellationToken)
                .ConfigureAwait(false)).Select(model => model.Id).ToArray();
        }

        if (profile.Provider == "ollama")
        {
            var service = new OllamaService(http);
            service.Configure(profile.Endpoint, profile.Model);
            await service.RefreshLocalModelsAsync(cancellationToken).ConfigureAwait(false);
            return service.AvailableModels;
        }
        return AiServiceCatalog.Get(profile.Provider).StaticModels?.Split('|', StringSplitOptions.RemoveEmptyEntries) ?? [];
    }

    public static string GetMagpieModelsEndpoint(string completionEndpoint)
    {
        if (!Uri.TryCreate(completionEndpoint, UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Magpie endpoint must be an absolute HTTP or HTTPS URL.", nameof(completionEndpoint));

        var path = endpoint.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
            path = path[..^"/chat/completions".Length];
        else if (path.EndsWith("/responses", StringComparison.OrdinalIgnoreCase))
            path = path[..^"/responses".Length];
        else if (!path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase) &&
                 !path.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Magpie endpoint must end in /v1, /v1/chat/completions, /v1/responses, or /v1/models.", nameof(completionEndpoint));

        var modelsPath = path.EndsWith("/models", StringComparison.OrdinalIgnoreCase) ? path : path + "/models";
        return new UriBuilder(endpoint) { Path = modelsPath, Query = "", Fragment = "" }.Uri.AbsoluteUri;
    }

    public static string GetMagpieProbeEndpoint(string completionEndpoint)
    {
        if (!Uri.TryCreate(completionEndpoint, UriKind.Absolute, out var endpoint) ||
            (endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("Magpie endpoint must be an absolute HTTP or HTTPS URL.", nameof(completionEndpoint));

        return new UriBuilder(endpoint)
        {
            Path = "/api/hello",
            Query = "",
            Fragment = "",
            UserName = "",
            Password = "",
        }.Uri.AbsoluteUri;
    }

    private static T Configure<T>(T service, Action<T> configure) { configure(service); return service; }
}
