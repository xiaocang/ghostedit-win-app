using System.Net;
using System.Text;
using GhostEdit.Core.Configuration;
using GhostEdit.Core.Corrections;

namespace GhostEdit.Core.Tests;

public sealed class EasyDictModelCatalogTests
{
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
}
