using System.Net;
using System.Text;
using System.Text.Json;
using GhostEdit.Core.Corrections;

namespace GhostEdit.Core.Tests;

public sealed class EasyDictCustomOpenAiProviderTests
{
    [Theory]
    [InlineData("", "empty response")]
    [InlineData("---", "no corrected text")]
    [InlineData("[CORRECTED][/CORRECTED]", "no corrected text")]
    [InlineData("[CORRECTED] \n [/CORRECTED]", "no corrected text")]
    public async Task CorrectAsync_RejectsMissingCorrectedBodyInsteadOfReportingUnchanged(string output, string expectedMessage)
    {
        using var client = new HttpClient(new StaticResponseHandler(ToSse(output)));
        var provider = new EasyDictCustomOpenAiProvider(
            client,
            "https://example.test/v1/chat/completions",
            "test-key",
            "test-model");

        var error = await Assert.ThrowsAsync<CorrectionException>(
            () => provider.CorrectAsync("Original sentence.", CancellationToken.None));

        Assert.Contains(expectedMessage, error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("[CORRECTED]Corrected sentence.[/CORRECTED]", "Corrected sentence.")]
    [InlineData("Original sentence.", "Original sentence.")]
    public async Task CorrectAsync_AcceptsValidCorrectedBodyAndUnchangedText(string output, string expected)
    {
        using var client = new HttpClient(new StaticResponseHandler(ToSse(output)));
        var provider = new EasyDictCustomOpenAiProvider(
            client,
            "https://example.test/v1/chat/completions",
            "test-key",
            "test-model");

        var result = await provider.CorrectAsync("Original sentence.", CancellationToken.None);

        Assert.Equal(expected, result);
    }

    [Fact]
    public async Task CorrectAsync_SendsSelectedLanguageToneAndCustomPromptToRequest()
    {
        var handler = new StaticResponseHandler(ToSse("Bonjour, monde."));
        using var client = new HttpClient(handler);
        var provider = new EasyDictCustomOpenAiProvider(
            client,
            "https://example.test/v1/chat/completions",
            "test-key",
            "test-model",
            new CorrectionPromptOptions("fr", "professional", "Preserve the brand name GhostEdit."),
            TimeSpan.FromSeconds(45));

        await provider.CorrectAsync("Hello world.", CancellationToken.None);

        using var request = JsonDocument.Parse(handler.RequestBody!);
        var messages = request.RootElement.GetProperty("messages");
        var systemPrompt = messages[0].GetProperty("content").GetString()!;
        Assert.Contains("Translate the text into French", systemPrompt, StringComparison.Ordinal);
        Assert.Contains("professional tone", systemPrompt, StringComparison.Ordinal);
        Assert.Contains("Preserve the brand name GhostEdit.", systemPrompt, StringComparison.Ordinal);
        Assert.Equal("Hello world.", messages[1].GetProperty("content").GetString());
    }

    private static string ToSse(string output) =>
        string.IsNullOrEmpty(output)
            ? "data: [DONE]\n\n"
            : $"data: {{\"choices\":[{{\"delta\":{{\"content\":{System.Text.Json.JsonSerializer.Serialize(output)}}}}}]}}\n\ndata: [DONE]\n\n";

    private sealed class StaticResponseHandler(string body) : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "text/event-stream"),
            };
        }
    }
}
