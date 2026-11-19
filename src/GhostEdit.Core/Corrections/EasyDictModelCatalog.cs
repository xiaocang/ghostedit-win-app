using Easydict.TranslationService.Services;
using Easydict.TranslationService.Services.ModelCatalog;
using Easydict.TranslationService.Services.AgentCli;
using GhostEdit.Core.Configuration;
using System.Text.Json;

namespace GhostEdit.Core.Corrections;

public static class EasyDictModelCatalog
{
    public sealed record OllamaCatalogResult(
        IReadOnlyList<string> Models,
        int LocalModelCount,
        int CloudModelCount,
        bool CloudCatalogAvailable);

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
            return (await FetchOllamaModelsAsync(http, profile, cancellationToken).ConfigureAwait(false)).Models;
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

    public static async Task<OllamaCatalogResult> FetchOllamaModelsAsync(
        HttpClient http,
        AiServiceProfile profile,
        CancellationToken cancellationToken = default)
    {
        var service = new OllamaService(http);
        service.Configure(profile.Endpoint, profile.Model);
        await service.RefreshLocalModelsAsync(cancellationToken).ConfigureAwait(false);
        var localModels = service.AvailableModels
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        IReadOnlyList<string> cloudModels;
        try
        {
            using var response = await http.GetAsync("https://ollama.com/api/tags", cancellationToken).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var content = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
            cloudModels = document.RootElement.TryGetProperty("models", out var models)
                ? models.EnumerateArray()
                    .Select(item => item.TryGetProperty("name", out var name) ? name.GetString() : null)
                    .OfType<string>()
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(ToOllamaCloudModelId)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray()
                : [];
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or TaskCanceledException)
        {
            return new OllamaCatalogResult(localModels, localModels.Length, 0, CloudCatalogAvailable: false);
        }

        var allModels = localModels.Concat(cloudModels)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new OllamaCatalogResult(allModels, localModels.Length, cloudModels.Count, CloudCatalogAvailable: true);
    }

    private static string ToOllamaCloudModelId(string modelId)
    {
        var trimmed = modelId.Trim();
        if (trimmed.EndsWith(":cloud", StringComparison.OrdinalIgnoreCase))
            return trimmed;

        var tagSeparator = trimmed.LastIndexOf(':');
        var modelName = tagSeparator > trimmed.LastIndexOf('/') ? trimmed[..tagSeparator] : trimmed;
        return modelName + ":cloud";
    }

    private static T Configure<T>(T service, Action<T> configure) { configure(service); return service; }
}
