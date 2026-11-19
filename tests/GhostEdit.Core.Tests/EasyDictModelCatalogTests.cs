using System.Net;
using System.Text;
using GhostEdit.Core.Configuration;
using GhostEdit.Core.Corrections;

namespace GhostEdit.Core.Tests;

public sealed class EasyDictModelCatalogTests
{
    [Fact]
    public async Task OllamaRefreshCombinesLocalModelsWithCloudNamesAsCloudModels()
    {
        var handler = new OllamaCatalogHandler(
            """{"models":[{"name":"minimax-m3:cloud"},{"name":"gemma4:e2b"}]}""",
            """{"models":[{"name":"gemma4:31b"},{"name":"gpt-oss:120b"},{"name":"minimax-m3.1-flash"}]}""");
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "ollama-local",
            Provider = "ollama",
            Endpoint = "http://ollama.test:11434/v1/chat/completions",
            Model = "minimax-m3:cloud"
        };

        var result = await EasyDictModelCatalog.FetchOllamaModelsAsync(http, profile);

        Assert.True(result.CloudCatalogAvailable);
        Assert.Equal(2, result.LocalModelCount);
        Assert.Equal(3, result.CloudModelCount);
        Assert.Equal(
            new[] { "minimax-m3:cloud", "gemma4:e2b", "gemma4:cloud", "gpt-oss:cloud", "minimax-m3.1-flash:cloud" },
            result.Models);
        Assert.Equal(2, handler.RequestCount);
    }

    [Fact]
    public async Task OllamaRefreshKeepsLocalModelsWhenCloudCatalogIsUnavailable()
    {
        var handler = new OllamaCatalogHandler(
            """{"models":[{"name":"llama3.2:latest"}]}""",
            cloudFailure: true);
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "ollama-local",
            Provider = "ollama",
            Endpoint = "http://ollama.test:11434/v1/chat/completions",
            Model = "llama3.2:latest"
        };

        var result = await EasyDictModelCatalog.FetchOllamaModelsAsync(http, profile);

        Assert.False(result.CloudCatalogAvailable);
        Assert.Equal("llama3.2:latest", Assert.Single(result.Models));
        Assert.Equal(1, result.LocalModelCount);
        Assert.Equal(0, result.CloudModelCount);
    }

    [Theory]
    [InlineData("http://127.0.0.1:3425/v1/chat/completions", "http://127.0.0.1:3425/v1/models")]
    [InlineData("http://127.0.0.1:3425/v1/responses", "http://127.0.0.1:3425/v1/models")]
    [InlineData("http://127.0.0.1:3425/v1", "http://127.0.0.1:3425/v1/models")]
    [InlineData("http://127.0.0.1:3425/v1/", "http://127.0.0.1:3425/v1/models")]
    [InlineData("http://127.0.0.1:3425/v1/models", "http://127.0.0.1:3425/v1/models")]
    [InlineData("https://gateway.example.com/v1/chat/completions?tenant=1#frag", "https://gateway.example.com/v1/models")]
    public void MagpieModelsEndpointIsDerivedFromTheCompletionEndpoint(string completionEndpoint, string expected)
    {
        Assert.Equal(expected, EasyDictModelCatalog.GetMagpieModelsEndpoint(completionEndpoint));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("/v1/models")]
    [InlineData("ftp://gateway.example.com/v1/models")]
    [InlineData("http://gateway.example.com/v2")]
    [InlineData("http://gateway.example.com/openai")]
    public void MagpieModelsEndpointRejectsUnsupportedEndpoints(string completionEndpoint)
    {
        Assert.Throws<ArgumentException>(() => EasyDictModelCatalog.GetMagpieModelsEndpoint(completionEndpoint));
    }

    [Theory]
    [InlineData("http://127.0.0.1:3425/v1/chat/completions", "http://127.0.0.1:3425/api/hello")]
    [InlineData("https://gateway.example.com/custom/v1/responses?tenant=1#frag", "https://gateway.example.com/api/hello")]
    [InlineData("https://user:secret@gateway.example.com/v1/models?tenant=1", "https://gateway.example.com/api/hello")]
    public void MagpieProbeEndpointUsesGatewayRootAndDropsSecretsAndSuffixes(string completionEndpoint, string expected)
    {
        Assert.Equal(expected, EasyDictModelCatalog.GetMagpieProbeEndpoint(completionEndpoint));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("/v1/models")]
    [InlineData("ftp://gateway.example.com/v1/models")]
    public void MagpieProbeEndpointRejectsNonHttpEndpoints(string completionEndpoint)
    {
        Assert.Throws<ArgumentException>(() => EasyDictModelCatalog.GetMagpieProbeEndpoint(completionEndpoint));
    }

    [Fact]
    public async Task MagpieRefreshReadsModelsFromTheDerivedV1ModelsEndpoint()
    {
        var handler = new RecordingHandler("""{"data":[{"id":"magpie/b"},{"id":"magpie/a"}]}""");
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "magpie-local",
            Provider = "magpie",
            Endpoint = "http://127.0.0.1:3425/v1/chat/completions",
            Model = "magpie/a"
        };

        var models = await EasyDictModelCatalog.FetchAsync(http, profile, apiKey: "local-key");

        Assert.Equal(new[] { "magpie/a", "magpie/b" }, models);
        Assert.Equal("http://127.0.0.1:3425/v1/models", handler.LastRequestUri);
        Assert.Equal("Bearer", handler.LastAuthorizationScheme);
    }

    private sealed class RecordingHandler(string responseBody) : HttpMessageHandler
    {
        public string? LastRequestUri { get; private set; }

        public string? LastAuthorizationScheme { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequestUri = request.RequestUri?.AbsoluteUri;
            LastAuthorizationScheme = request.Headers.Authorization?.Scheme;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class OllamaCatalogHandler(
        string localResponse,
        string cloudResponse = "{}",
        bool cloudFailure = false) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            if (request.RequestUri?.Host == "ollama.com")
            {
                if (cloudFailure)
                    throw new HttpRequestException("Synthetic offline cloud catalog.");
                return Task.FromResult(Response(cloudResponse));
            }

            return Task.FromResult(Response(localResponse));
        }

        private static HttpResponseMessage Response(string content) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(content, Encoding.UTF8, "application/json")
        };
    }
}
