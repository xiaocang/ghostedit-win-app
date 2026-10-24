using System.Net;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Easydict.TranslationService.Models;
using GhostEdit.Core.Configuration;
using GhostEdit.Core.Corrections;
using GhostEdit.App.Platform;
using Easydict.TranslationService.Services.AgentCli;

namespace GhostEdit.Core.Tests;

public sealed class EasyDictProviderFactoryTests
{
    [Theory]
    [InlineData("openai", "https://api.openai.com/v1/responses")]
    [InlineData("deepseek", "https://api.deepseek.com/v1/chat/completions")]
    [InlineData("groq", "https://api.groq.com/openai/v1/chat/completions")]
    [InlineData("zhipu", "https://open.bigmodel.cn/api/paas/v4/chat/completions")]
    [InlineData("kimi", "https://api.moonshot.cn/v1/chat/completions")]
    [InlineData("github-models", "https://models.github.ai/inference/chat/completions")]
    [InlineData("openrouter", "https://openrouter.ai/api/v1/chat/completions")]
    [InlineData("orcarouter", "https://api.orcarouter.ai/v1/chat/completions")]
    public async Task OpenAiCompatibleServices_PostToConfiguredProtocolEndpoint(string id, string endpoint)
    {
        var handler = new CaptureHandler(HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile { Id = "p", Provider = id, Endpoint = endpoint, Model = "test-model" };
        var provider = EasyDictProviderFactory.Create(http, profile, "test-key", new CorrectionPromptOptions(), TimeSpan.FromSeconds(5));

        await Assert.ThrowsAnyAsync<Exception>(() => provider.CorrectAsync("hello", CancellationToken.None));

        Assert.Equal(new Uri(endpoint), handler.RequestUri);
        Assert.Equal("Bearer", handler.AuthorizationScheme);
        Assert.Equal("test-key", handler.AuthorizationParameter);
    }

    [Fact]
    public async Task CustomCompatibleServiceCanSendWithoutApiKey()
    {
        var handler = new CaptureHandler(HttpStatusCode.Unauthorized);
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "custom", Provider = "custom-openai", Endpoint = "http://gateway.test/v1/chat/completions", Model = "model-a"
        };
        var provider = EasyDictProviderFactory.Create(http, profile, "", new CorrectionPromptOptions(), TimeSpan.FromSeconds(5));

        await Assert.ThrowsAnyAsync<Exception>(() => provider.CorrectAsync("hello", CancellationToken.None));

        Assert.Equal(new Uri(profile.Endpoint), handler.RequestUri);
        Assert.Null(handler.AuthorizationScheme);
    }

    [Fact]
    public async Task GeminiUsesNativeEndpointAndCallerPromptOverrides()
    {
        var response = "data: {\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"Bonjour\"}]}}]}\n\n";
        var handler = new CaptureHandler(HttpStatusCode.OK, response);
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile { Id = "gemini", Provider = "gemini", Model = "gemini-2.5-flash" };
        var provider = EasyDictProviderFactory.Create(http, profile, "gemini-test-key",
            new CorrectionPromptOptions("fr", "professional", "Keep brand names."), TimeSpan.FromSeconds(5));

        var result = await provider.CorrectAsync("Hello", CancellationToken.None);

        Assert.Equal("Bonjour", result);
        Assert.Equal("POST", handler.Method);
        Assert.Contains("models/gemini-2.5-flash:streamGenerateContent", handler.RequestUri!.AbsolutePath);
        Assert.Equal("gemini-test-key", handler.RequestUri.Query.Split('&').Single(q => q.StartsWith("key=", StringComparison.Ordinal))[4..]);
        using var body = JsonDocument.Parse(handler.RequestBody!);
        Assert.Contains("Translate the text into French", body.RootElement.GetProperty("systemInstruction").GetProperty("parts")[0].GetProperty("text").GetString());
        Assert.Equal("Hello", body.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task OpenAiResponsesProtocolParsesSuccessfulOutputAndSendsPrompts()
    {
        const string sse = "event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"delta\":\"Corrected sentence.\"}\n\nevent: response.completed\ndata: {\"type\":\"response.completed\"}\n\n";
        var handler = new CaptureHandler(HttpStatusCode.OK, sse);
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "openai", Provider = "openai", Endpoint = "https://api.openai.com/v1/responses", Model = "gpt-5.4-mini"
        };
        var provider = EasyDictProviderFactory.Create(http, profile, "test-key",
            new CorrectionPromptOptions("fr", "professional", "SYSTEM_MARKER"), TimeSpan.FromSeconds(5));

        var result = await provider.CorrectAsync("Hello original.", CancellationToken.None);

        Assert.Equal("Corrected sentence.", result);
        Assert.Equal(new Uri(profile.Endpoint), handler.RequestUri);
        Assert.Contains("SYSTEM_MARKER", handler.RequestBody, StringComparison.Ordinal);
        Assert.Contains("Hello original.", handler.RequestBody, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("auto", "Keep the input language. Do not translate.")]
    [InlineData("fr", "Translate the text into French while correcting it. If the text is already in French, correct it without translating.")]
    [InlineData("en", "Translate the text into English while correcting it. If the text is already in English, correct it without translating.")]
    public async Task HttpProviderSendsTheSelectedCorrectionLanguageContract(string targetLanguage, string expected)
    {
        const string response = "data: {\"choices\":[{\"delta\":{\"content\":\"Corrected output\"}}]}\n\ndata: [DONE]\n\n";
        var handler = new CaptureHandler(HttpStatusCode.OK, response);
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "p", Provider = "deepseek", Endpoint = "https://api.deepseek.com/v1/chat/completions", Model = "deepseek-chat"
        };
        var provider = EasyDictProviderFactory.Create(http, profile, "key",
            new CorrectionPromptOptions(targetLanguage), TimeSpan.FromSeconds(5));

        Assert.Equal("Corrected output", await provider.CorrectAsync("Source text", CancellationToken.None));
        using var body = JsonDocument.Parse(handler.RequestBody!);
        var systemPrompt = body.RootElement.GetProperty("messages").EnumerateArray()
            .Single(message => message.GetProperty("role").GetString() == "system")
            .GetProperty("content").GetString();
        Assert.Contains(expected, systemPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("never translate", systemPrompt, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CancellationFlowsThroughProviderToTransport()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
        using var http = new HttpClient(new BlockingHandler());
        var profile = new AiServiceProfile
        {
            Id = "p", Provider = "deepseek", Endpoint = "https://api.deepseek.com/v1/chat/completions", Model = "deepseek-chat"
        };
        var provider = EasyDictProviderFactory.Create(http, profile, "key", new CorrectionPromptOptions(), TimeSpan.FromSeconds(5));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.CorrectAsync("hello", cancellation.Token));
    }

    [Fact]
    public void RequiredProviderRejectsMissingApiKeyBeforeAnyRequest()
    {
        var handler = new CaptureHandler(HttpStatusCode.OK, "{}");
        using var http = new HttpClient(handler);
        var profile = new AiServiceProfile
        {
            Id = "p", Provider = "deepseek", Endpoint = "https://api.deepseek.com/v1/chat/completions", Model = "deepseek-chat"
        };

        var error = Assert.Throws<CorrectionException>(() => EasyDictProviderFactory.Create(http, profile, "", new CorrectionPromptOptions(), TimeSpan.FromSeconds(5)));

        Assert.Contains("DeepSeek", error.Message, StringComparison.Ordinal);
        Assert.Null(handler.RequestUri);
    }

    [Fact]
    public void AddingAnotherProviderPreservesExistingProfileAndItsProtectedKey()
    {
        var existing = new AiServiceProfile
        {
            Id = "custom-1", Provider = "custom-openai", Name = "Private gateway", Endpoint = "https://gateway.test/v1/chat/completions",
            Model = "model-a", ProtectedApiKey = "already-encrypted"
        };
        var added = new AiServiceProfile { Id = "deepseek-1", Provider = "deepseek", Name = "DeepSeek", Model = "deepseek-chat" };

        var profiles = AiServiceProfileOperations.AddIndependent([existing], added);

        Assert.Equal(existing, profiles[0]);
        Assert.Equal(added, profiles[1]);
    }

    [Fact]
    public void DefaultServiceChoiceSurvivesSwitchingToAnotherProfile()
    {
        var profiles = new[]
        {
            new AiServiceProfile { Id = "a", Provider = "custom-openai" },
            new AiServiceProfile { Id = "b", Provider = "deepseek" },
        };

        var currentDefault = AiServiceProfileOperations.UpdateDefault("b", profiles, "a", isChecked: true);
        currentDefault = AiServiceProfileOperations.UpdateDefault(currentDefault, profiles, "b", isChecked: false);

        Assert.Equal("a", currentDefault);
    }

    [Theory]
    [InlineData("---")]
    [InlineData("[CORRECTED][/CORRECTED]")]
    public async Task EveryProviderAdapterRejectsEmptyCorrectionBodies(string body)
    {
        var payload = $"data: {{\"choices\":[{{\"delta\":{{\"content\":{JsonSerializer.Serialize(body)}}}}}]}}\n\ndata: [DONE]\n\n";
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK, payload));
        var profile = new AiServiceProfile
        {
            Id = "p", Provider = "deepseek", Endpoint = "https://api.deepseek.com/v1/chat/completions", Model = "deepseek-chat"
        };
        var provider = EasyDictProviderFactory.Create(http, profile, "key", new CorrectionPromptOptions(), TimeSpan.FromSeconds(5));

        var error = await Assert.ThrowsAsync<CorrectionException>(() => provider.CorrectAsync("original", CancellationToken.None));
        Assert.Contains("no corrected text", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CodexUsesTheExplicitExecutablePathWhenConfigured()
    {
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK));
        var service = new CodexCliService(http);
        service.Configure(true, "gpt-5.6-luna", executablePath: @"C:\Tools With Spaces\codex.exe");

        Assert.Equal(@"C:\Tools With Spaces\codex.exe", service.ExecutablePath);
    }

    [Theory]
    [InlineData("claude-code")]
    [InlineData("codex")]
    public async Task CliProvidersRunExplicitExecutableFromUnicodeInputAndSpacedPath(string providerId)
    {
        var cliPath = CreateFakeCliCopy();
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK));
        var profile = new AiServiceProfile
        {
            Id = "cli", Provider = providerId, Name = providerId, Model = "test-model", ExecutablePath = cliPath
        };
        var provider = EasyDictProviderFactory.Create(http, profile, "",
            new CorrectionPromptOptions("fr", CustomPrompt: "SYSTEM_MARKER"), TimeSpan.FromSeconds(5));

        var result = await provider.CorrectAsync("你好 👋 café", CancellationToken.None);

        Assert.Equal("Matched Unicode input.", result);
        var cliDirectory = Path.GetDirectoryName(cliPath)!;
        var stdin = JsonSerializer.Deserialize<string>(await File.ReadAllTextAsync(Path.Combine(cliDirectory, "fake.stdin.json")));
        Assert.Contains("你好 👋 café", stdin, StringComparison.Ordinal);
        var systemPrompt = await File.ReadAllTextAsync(Path.Combine(cliDirectory, "fake.system.txt"));
        Assert.Contains("Translate the text into French", systemPrompt, StringComparison.Ordinal);
        Assert.Contains("If the text is already in French, correct it without translating", systemPrompt, StringComparison.Ordinal);
        Assert.DoesNotContain("never translate", systemPrompt, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(cliDirectory, "fake.pid")));
    }

    [Theory]
    [InlineData("claude-code")]
    [InlineData("codex")]
    public async Task CliProvidersReportProcessFailureAndMalformedOutput(string providerId)
    {
        var cliPath = CreateFakeCliCopy();
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK));
        var prompt = new CorrectionPromptOptions();
        var failed = EasyDictProviderFactory.Create(http,
            new AiServiceProfile { Id = "cli", Provider = providerId, Model = "fail", ExecutablePath = cliPath },
            "", prompt, TimeSpan.FromSeconds(5));
        await Assert.ThrowsAnyAsync<Exception>(() => failed.CorrectAsync("input", CancellationToken.None));

        var malformed = EasyDictProviderFactory.Create(http,
            new AiServiceProfile { Id = "cli", Provider = providerId, Model = "malformed", ExecutablePath = cliPath },
            "", prompt, TimeSpan.FromSeconds(5));
        await Assert.ThrowsAnyAsync<Exception>(() => malformed.CorrectAsync("input", CancellationToken.None));
    }

    [Theory]
    [InlineData("claude-code")]
    [InlineData("codex")]
    public async Task CliProvidersKillChildProcessOnCancellation(string providerId)
    {
        var cliPath = CreateFakeCliCopy();
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK));
        var provider = EasyDictProviderFactory.Create(http,
            new AiServiceProfile { Id = "cli", Provider = providerId, Model = "hang", ExecutablePath = cliPath },
            "", new CorrectionPromptOptions(), TimeSpan.FromSeconds(5));
        using var cancellation = new CancellationTokenSource();
        var pending = provider.CorrectAsync("input", cancellation.Token);
        var cliDirectory = Path.GetDirectoryName(cliPath)!;
        await WaitForFileAsync(Path.Combine(cliDirectory, "hang-ready"), TimeSpan.FromSeconds(8));
        var pidFile = Path.Combine(cliDirectory, "fake.pid");
        Assert.True(File.Exists(pidFile));
        var pid = int.Parse(await File.ReadAllTextAsync(pidFile));
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await Task.Delay(100);
        Assert.False(IsProcessRunning(pid));
    }

    [Fact]
    public async Task HostShutdownAfterCliHangWaitsUntilChildProcessIsCleanedUp()
    {
        var cliPath = CreateFakeCliCopy();
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK));
        var provider = EasyDictProviderFactory.Create(http,
            new AiServiceProfile { Id = "cli", Provider = "claude-code", Model = "hang", ExecutablePath = cliPath },
            "", new CorrectionPromptOptions(), TimeSpan.FromSeconds(30));
        var hostLifetime = new ActiveCorrectionLifetime();
        _ = hostLifetime.Start(token => provider.CorrectAsync("input", token));

        var cliDirectory = Path.GetDirectoryName(cliPath)!;
        await WaitForFileAsync(Path.Combine(cliDirectory, "hang-ready"), TimeSpan.FromSeconds(8));
        var pid = int.Parse(await File.ReadAllTextAsync(Path.Combine(cliDirectory, "fake.pid")));

        await hostLifetime.CancelAndWaitAsync(TimeSpan.FromSeconds(8));

        Assert.False(hostLifetime.IsRunning);
        Assert.False(IsProcessRunning(pid));
    }

    [Fact]
    public async Task SettingsConnectionOperationRemainsTrackedAfterWindowCloseUntilCliCleanup()
    {
        var cliPath = CreateFakeCliCopy();
        using var http = new HttpClient(new CaptureHandler(HttpStatusCode.OK));
        var provider = EasyDictProviderFactory.Create(http,
            new AiServiceProfile { Id = "cli", Provider = "claude-code", Model = "hang", ExecutablePath = cliPath },
            "", new CorrectionPromptOptions(), TimeSpan.FromSeconds(30));
        var operations = new ApplicationOperationRegistry();
        using var windowLifetime = new CancellationTokenSource();

        var connectionTask = RunSettingsConnectionAsync();
        async Task RunSettingsConnectionAsync()
        {
            using var operation = CancellationTokenSource.CreateLinkedTokenSource(windowLifetime.Token);
            using var lease = operations.Track(operation);
            try { await provider.CorrectAsync("connection test", operation.Token); }
            catch (OperationCanceledException) { }
            // Model the async settings handler still unwinding after the window has closed.
            await Task.Delay(200);
        }

        var cliDirectory = Path.GetDirectoryName(cliPath)!;
        await WaitForFileAsync(Path.Combine(cliDirectory, "hang-ready"), TimeSpan.FromSeconds(8));
        var pid = int.Parse(await File.ReadAllTextAsync(Path.Combine(cliDirectory, "fake.pid")));

        windowLifetime.Cancel(); // SettingsWindow.Closed cancels but does not await the provider.
        Assert.Equal(1, operations.PendingCount);
        var hostExited = false;
        await operations.CancelAndWaitAsync(TimeSpan.FromSeconds(8));
        hostExited = true;
        await connectionTask;

        Assert.True(hostExited);
        Assert.Equal(0, operations.PendingCount);
        Assert.False(IsProcessRunning(pid));
    }

    [Fact]
    public async Task CliProcessRunnerKillsProcessWhenItsTimeoutExpires()
    {
        var cliPath = CreateFakeCliCopy();
        var runner = new AgentCliProcessRunner();
        async Task ConsumeAsync()
        {
            await foreach (var _ in runner.RunLinesAsync(cliPath, ["--model", "hang"], "", TimeSpan.FromSeconds(2))) { }
        }

        var pending = ConsumeAsync();
        var cliDirectory = Path.GetDirectoryName(cliPath)!;
        await WaitForFileAsync(Path.Combine(cliDirectory, "hang-ready"), TimeSpan.FromSeconds(8));
        await Assert.ThrowsAsync<TimeoutException>(() => pending);

        var pidFile = Path.Combine(cliDirectory, "fake.pid");
        var pid = int.Parse(await File.ReadAllTextAsync(pidFile));
        await Task.Delay(100);
        Assert.False(IsProcessRunning(pid));
    }

    private static string CreateFakeCliCopy()
    {
        var source = Path.Combine(AppContext.BaseDirectory, "Fake CLI");
        var target = Path.Combine(Path.GetTempPath(), $"GhostEdit Fake CLI {Guid.NewGuid():N}");
        Directory.CreateDirectory(target);
        foreach (var file in new[] { "FakeAiCli.exe", "FakeAiCli.dll", "FakeAiCli.runtimeconfig.json" })
            File.Copy(Path.Combine(source, file), Path.Combine(target, file));
        return Path.Combine(target, "FakeAiCli.exe");
    }

    private static bool IsProcessRunning(int processId)
    {
        try { using var process = Process.GetProcessById(processId); return !process.HasExited; }
        catch (ArgumentException) { return false; }
    }

    private static async Task WaitForFileAsync(string path, TimeSpan timeout)
    {
        var stopAt = DateTime.UtcNow + timeout;
        while (!File.Exists(path))
        {
            if (DateTime.UtcNow >= stopAt) throw new TimeoutException($"Timed out waiting for process marker: {Path.GetFileName(path)}");
            await Task.Delay(20);
        }
    }

    private sealed class CaptureHandler(HttpStatusCode status, string body = "{}") : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public string? AuthorizationScheme { get; private set; }
        public string? AuthorizationParameter { get; private set; }
        public string? RequestBody { get; private set; }
        public string? Method { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            Method = request.Method.Method;
            AuthorizationScheme = request.Headers.Authorization?.Scheme;
            AuthorizationParameter = request.Headers.Authorization?.Parameter;
            RequestBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class BlockingHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("unreachable");
        }
    }
}
