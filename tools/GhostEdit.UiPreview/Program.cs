using System.IO;
using System.Windows;
using Application = System.Windows.Application;
using GhostEdit.App.Configuration;
using GhostEdit.App.Platform;
using GhostEdit.Core.Configuration;

namespace GhostEdit.UiPreview;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var capturePath = args.Length >= 2 && args[0] == "--capture" ? Path.GetFullPath(args[1]) : null;
        var capturePage = args.Length >= 4 && args[2] == "--page" ? args[3] : "general";
        var languageIndex = Array.IndexOf(args, "--ui-language");
        var interfaceLanguage = languageIndex >= 0 && languageIndex + 1 < args.Length ? args[languageIndex + 1] : "system";
        var resultFixtureIndex = Array.IndexOf(args, "--result-fixture");
        var resultFixturePath = resultFixtureIndex >= 0 && resultFixtureIndex + 1 < args.Length
            ? Path.GetFullPath(args[resultFixtureIndex + 1])
            : null;
        var modelIndex = Array.IndexOf(args, "--codex-model");
        var codexModel = modelIndex >= 0 && modelIndex + 1 < args.Length ? args[modelIndex + 1] : "";
        var providerIndex = Array.IndexOf(args, "--provider");
        var provider = providerIndex >= 0 && providerIndex + 1 < args.Length ? args[providerIndex + 1] : "codex";
        var width = ReadDimension(args, "--width", 900);
        var height = ReadDimension(args, "--height", 640);
        var openServiceSettingsForUiTest = args.Contains("--test-provider-dropdown", StringComparer.Ordinal);
        var allowModelRefreshInPreview = args.Contains("--allow-model-refresh", StringComparer.Ordinal);
        var previewDirectory = Path.Combine(Path.GetTempPath(), $"GhostEdit-UiPreview-{Guid.NewGuid():N}");
        Directory.CreateDirectory(previewDirectory);

        var settingsStore = new SettingsStore(Path.Combine(previewDirectory, "settings.json"));
        var providerDefinition = AiServiceCatalog.Get(provider);
        settingsStore.Save(new UserSettings
        {
            Endpoint = providerDefinition.DefaultEndpoint,
            Model = providerDefinition.DefaultModel,
            ProtectedApiKey = "",
            LaunchAtStartup = false,
            PlaySoundOnSuccess = false,
            NotifyOnSuccess = false,
            DiagnosticLogging = false,
            InterfaceLanguage = interfaceLanguage,
            AiServices =
            [
                new AiServiceProfile
                {
                    Id = $"ui-preview-{provider}",
                    Provider = provider,
                    Name = providerDefinition.Name,
                    Endpoint = providerDefinition.DefaultEndpoint,
                    Model = string.IsNullOrEmpty(codexModel) ? providerDefinition.DefaultModel : codexModel,
                    Enabled = true,
                },
            ],
            DefaultServiceId = $"ui-preview-{provider}",
        });

        var hotkey = new GlobalHotkeyService();
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        try
        {
            app.Run(new PreviewWindow(settingsStore, hotkey, capturePath, capturePage, resultFixturePath,
                openServiceSettingsForUiTest, allowModelRefreshInPreview, width, height));
        }
        finally
        {
            hotkey.Dispose();
            try { Directory.Delete(previewDirectory, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static double ReadDimension(string[] args, string name, double fallback)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length && double.TryParse(args[index + 1], out var value)
            ? value
            : fallback;
    }
}
