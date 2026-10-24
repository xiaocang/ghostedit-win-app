using GhostEdit.Core.Corrections;

namespace GhostEdit.Core.Tests;

public sealed class CorrectionWorkflowTests
{
    [Fact]
    public async Task CorrectAsync_PropagatesCancellation()
    {
        var provider = new CancellationAwareProvider();
        var workflow = new CorrectionWorkflow(provider);
        using var cancellation = new CancellationTokenSource();

        var pending = workflow.CorrectAsync(new CorrectionRequest("Please review this."), cancellation.Token);
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task CorrectAsync_DiscardsProviderResultThatArrivesAfterCancellation()
    {
        var provider = new LateProvider();
        var workflow = new CorrectionWorkflow(provider);
        using var cancellation = new CancellationTokenSource();

        var pending = workflow.CorrectAsync(new CorrectionRequest("Please review this."), cancellation.Token);
        await provider.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cancellation.Cancel();
        provider.Complete("Please reviewed this.");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }

    [Fact]
    public async Task CorrectAsync_ReturnsRestoredTextAndDiff()
    {
        var provider = new ReplacingProvider(text => text.Replace("Shee go", "She goes", StringComparison.Ordinal));
        var workflow = new CorrectionWorkflow(provider);

        var result = await workflow.CorrectAsync(new CorrectionRequest("Shee go to C:\\work\\draft.txt"));

        Assert.Equal("She goes to C:\\work\\draft.txt", result.CorrectedText);
        Assert.Contains(result.Diff, segment => segment.Kind == GhostEdit.Core.Text.DiffKind.Insertion);
        Assert.Contains(result.Diff, segment => segment.Kind == GhostEdit.Core.Text.DiffKind.Deletion);
    }

    [Fact]
    public async Task CorrectAsync_ReportsUnchangedWithoutNormalizingOriginalWhitespace()
    {
        var provider = new ReplacingProvider(text => text);
        var workflow = new CorrectionWorkflow(provider);
        const string original = "  Keep this as-is.\r\n";

        var result = await workflow.CorrectAsync(new CorrectionRequest(original));

        Assert.True(result.IsUnchanged);
        Assert.Equal(original, result.CorrectedText);
    }

    [Fact]
    public async Task CorrectAsync_SanitizesProviderFailures()
    {
        var workflow = new CorrectionWorkflow(new FailingProvider());

        var error = await Assert.ThrowsAsync<CorrectionException>(
            () => workflow.CorrectAsync(new CorrectionRequest("Please review this.")));

        Assert.Equal("The correction service could not complete the request.", error.Message);
        Assert.DoesNotContain("private detail", error.Message, StringComparison.Ordinal);
    }

    private sealed class CancellationAwareProvider : ICorrectionProvider
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Name => "offline test provider";

        public async Task<string> CorrectAsync(string text, CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return text;
        }
    }

    private sealed class LateProvider : ICorrectionProvider
    {
        private readonly TaskCompletionSource<string> _result = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public string Name => "offline late provider";

        public Task<string> CorrectAsync(string text, CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            return _result.Task; // Deliberately ignores cancellation to simulate a late transport result.
        }

        public void Complete(string text) => _result.TrySetResult(text);
    }

    private sealed class ReplacingProvider(Func<string, string> replace) : ICorrectionProvider
    {
        public string Name => "offline replacement provider";
        public Task<string> CorrectAsync(string text, CancellationToken cancellationToken) =>
            Task.FromResult(replace(text));
    }

    private sealed class FailingProvider : ICorrectionProvider
    {
        public string Name => "offline failing provider";
        public Task<string> CorrectAsync(string text, CancellationToken cancellationToken) =>
            Task.FromException<string>(new InvalidOperationException("private detail"));
    }
}
