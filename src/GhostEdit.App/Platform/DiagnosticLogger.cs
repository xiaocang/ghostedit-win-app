using System.IO;

namespace GhostEdit.App.Platform;

public static class DiagnosticLogger
{
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "GhostEdit", "logs", "diagnostics.log");

    public static void Write(bool enabled, string eventCode)
    {
        if (!enabled) return;
        if (eventCode.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or '-'))) return;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"{DateTimeOffset.UtcNow:O} {eventCode}{Environment.NewLine}");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
