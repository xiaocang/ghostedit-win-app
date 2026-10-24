using GhostEdit.Core.Text;

namespace GhostEdit.Core.Corrections;

public sealed record CorrectionRequest(string Text, TimeSpan? Timeout = null);

public sealed record CorrectionResult(
    string OriginalText,
    string CorrectedText,
    string ProviderName,
    IReadOnlyList<DiffSegment> Diff,
    bool IsUnchanged);

public interface ICorrectionProvider
{
    string Name { get; }
    Task<string> CorrectAsync(string text, CancellationToken cancellationToken);
}

public sealed class CorrectionException(string message, Exception? innerException = null)
    : Exception(message, innerException);
