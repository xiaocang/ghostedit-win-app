using GhostEdit.Core.Text;

namespace GhostEdit.Core.Corrections;

/// <summary>Host-independent correction pipeline with strict protected-token validation.</summary>
public sealed class CorrectionWorkflow
{
    private readonly ICorrectionProvider _provider;

    public CorrectionWorkflow(ICorrectionProvider provider) =>
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));

    public async Task<CorrectionResult> CorrectAsync(
        CorrectionRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Text))
            throw new CorrectionException("Select some text before correcting it.");

        using var timeout = request.Timeout is { } duration
            ? new CancellationTokenSource(duration)
            : null;
        using var linked = timeout is null
            ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        var protectedText = TokenProtector.Protect(request.Text);
        string providerOutput;
        try
        {
            providerOutput = await _provider.CorrectAsync(protectedText.Text, linked.Token).ConfigureAwait(false);
            linked.Token.ThrowIfCancellationRequested();
        }
        catch (CorrectionException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex) when (timeout?.IsCancellationRequested == true)
        {
            throw new CorrectionException("The correction request timed out.", ex);
        }
        catch (Exception ex)
        {
            throw new CorrectionException("The correction service could not complete the request.", ex);
        }

        if (!protectedText.TryRestore(providerOutput, out var restored))
            throw new CorrectionException("The correction service changed or removed protected text. The result was discarded.");

        linked.Token.ThrowIfCancellationRequested();

        var unchanged = string.Equals(
            request.Text.Trim(), restored.Trim(), StringComparison.Ordinal);
        var corrected = unchanged ? request.Text : restored;
        return new CorrectionResult(
            request.Text,
            corrected,
            _provider.Name,
            TextDiff.Create(request.Text, corrected),
            unchanged);
    }
}
