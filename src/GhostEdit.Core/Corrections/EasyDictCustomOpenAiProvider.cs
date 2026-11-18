using System.Text;
using Easydict.Llm.Streaming;
using Easydict.TranslationService.Models;
using Easydict.TranslationService.Services;

namespace GhostEdit.Core.Corrections;

/// <summary>Adapts EasyDict's Custom OpenAI-compatible grammar correction service.</summary>
public sealed class EasyDictCustomOpenAiProvider : ICorrectionProvider
{
    private const string CorrectedOpenTag = "[CORRECTED]";
    private const string CorrectedCloseTag = "[/CORRECTED]";
    private readonly GhostEditOpenAiService _service;
    private readonly string _displayName;
    private readonly int _timeoutMs;

    public EasyDictCustomOpenAiProvider(
        HttpClient httpClient,
        string endpoint,
        string? apiKey,
        string model,
        CorrectionPromptOptions? promptOptions = null,
        TimeSpan? timeout = null,
        string displayName = "Custom OpenAI-compatible")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(endpoint);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        _service = new GhostEditOpenAiService(httpClient ?? throw new ArgumentNullException(nameof(httpClient)), endpoint, apiKey ?? "", model, promptOptions ?? new CorrectionPromptOptions());
        _displayName = displayName;
        _timeoutMs = (int)Math.Clamp((timeout ?? TimeSpan.FromSeconds(30)).TotalMilliseconds, 1_000, int.MaxValue);
    }

    public string Name => _displayName;

    public async Task<string> CorrectAsync(string text, CancellationToken cancellationToken)
    {
        var request = new GrammarCorrectionRequest
        {
            Text = text,
            IncludeExplanations = false,
            TimeoutMs = _timeoutMs,
        };
        var chunks = new StringBuilder();
        await foreach (var chunk in _service.CorrectGrammarStreamAsync(request, cancellationToken)
                           .WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            chunks.Append(chunk);
        }

        var rawOutput = chunks.ToString();
        CorrectionResponseValidator.EnsureHasBody(rawOutput);

        var parsed = GrammarCorrectionParser.Parse(rawOutput, text, Name, 0);
        if (string.IsNullOrWhiteSpace(parsed.CorrectedText))
            throw new CorrectionException("The correction service returned no corrected text.");
        return parsed.CorrectedText;
    }

    private sealed class GhostEditOpenAiService(
        HttpClient httpClient,
        string endpoint,
        string apiKey,
        string model,
        CorrectionPromptOptions promptOptions) : BaseOpenAIService(httpClient)
    {
        private static readonly IReadOnlyList<Language> Languages = Enum.GetValues<Language>();

        public override string ServiceId => "ghostedit-openai-compatible";
        public override string DisplayName => "Custom OpenAI-compatible";
        public override bool RequiresApiKey => false;
        public override bool IsConfigured => !string.IsNullOrWhiteSpace(endpoint);
        public override IReadOnlyList<Language> SupportedLanguages => Languages;
        public override string Endpoint => endpoint;
        public override string ApiKey => apiKey;
        public override string Model => model;
        public override double Temperature => 0.2;

        protected override List<ChatMessage> BuildGrammarCorrectionMessages(GrammarCorrectionRequest request) =>
        [
            new(ChatRole.System, promptOptions.BuildSystemPrompt()),
            new(ChatRole.User, request.Text),
        ];
    }
}
