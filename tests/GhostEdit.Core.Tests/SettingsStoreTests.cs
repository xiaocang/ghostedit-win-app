using GhostEdit.App.Configuration;
using GhostEdit.App.Views;
using GhostEdit.App.Localization;
using GhostEdit.Core.Configuration;

namespace GhostEdit.Core.Tests;

public sealed class SettingsStoreTests
{
    [Fact]
    public void Load_NormalizesExplicitNullsNullProfilesAndUnknownFields_ThenPersistsNormalizedSettings()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, """
            {
              "TargetLanguage": null,
              "TonePreset": null,
              "CustomPrompt": null,
              "DefaultServiceId": null,
              "AiServices": [null, {"Id": null, "Provider": "custom-openai", "Name": null, "Endpoint": null, "Model": null, "ProtectedApiKey": null, "ExecutablePath": null}, {"Id":"bad", "Provider":"unknown-provider"}],
              "FutureSetting": {"ignored": true}
            }
            """);

        var store = new SettingsStore(path);
        var loaded = store.Load();

        Assert.Equal("auto", loaded.TargetLanguage);
        Assert.Equal("default", loaded.TonePreset);
        Assert.Equal("", loaded.CustomPrompt);
        var profile = Assert.Single(loaded.AiServices);
        Assert.False(string.IsNullOrWhiteSpace(profile.Id));
        Assert.Equal("Custom OpenAI-compatible", profile.Name);
        Assert.Equal("http://localhost:1234/v1/chat/completions", profile.Endpoint);
        Assert.Equal("", profile.Model);
        Assert.Equal(profile.Id, loaded.DefaultServiceId);

        store.Save(loaded);
        var restarted = new SettingsStore(path).Load();
        Assert.Single(restarted.AiServices);
        Assert.Equal(loaded.TargetLanguage, restarted.TargetLanguage);
        Assert.Equal(loaded.TonePreset, restarted.TonePreset);
        Assert.Equal(loaded.DefaultServiceId, restarted.DefaultServiceId);
        Assert.Equal(loaded.AiServices[0], restarted.AiServices[0]);
    }

    [Fact]
    public void Load_MigratesLegacyRootServiceAndNullConfigurationSafely()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, """
            {"Endpoint":"https://gateway.example/v1/chat/completions","Model":"legacy-model","ProtectedApiKey":"protected-value","TargetLanguage":null,"TonePreset":null,"AiServices":[]}
            """);

        var loaded = new SettingsStore(path).Load();
        var profile = Assert.Single(loaded.AiServices);
        Assert.Equal("legacy-default", profile.Id);
        Assert.Equal("custom-openai", profile.Provider);
        Assert.Equal("https://gateway.example/v1/chat/completions", profile.Endpoint);
        Assert.Equal("legacy-model", profile.Model);
        Assert.Equal("protected-value", profile.ProtectedApiKey);
        Assert.Equal("auto", loaded.TargetLanguage);
        Assert.Equal("default", loaded.TonePreset);
        Assert.Equal(profile.Id, loaded.DefaultServiceId);

        var store = new SettingsStore(path);
        store.Save(loaded);
        var restarted = new SettingsStore(path).Load();
        Assert.Equal(loaded.DefaultServiceId, restarted.DefaultServiceId);
        Assert.Equal(loaded.AiServices[0], restarted.AiServices[0]);
    }

    [Fact]
    public void Normalize_UsesDefaultsWhenSettingsObjectIsNull()
    {
        var normalized = SettingsStore.Normalize(null);
        Assert.Equal("auto", normalized.TargetLanguage);
        Assert.Equal("default", normalized.TonePreset);
        Assert.Equal(0.10, normalized.FloaterOpacity);
        Assert.Empty(normalized.AiServices);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.10, 0.10)]
    [InlineData(0.42, 0.42)]
    [InlineData(-0.05, 0.0)]
    public void Normalize_AllowsTransparentBackgroundAndPreservesOpacity(double input, double expected)
    {
        Assert.Equal(expected, SettingsStore.Normalize(new UserSettings { FloaterOpacity = input }).FloaterOpacity);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.10)]
    [InlineData(0.42)]
    public void SaveAndReload_PreservesTransparentDefaultAndExistingExplicitOpacity(double opacity)
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        new SettingsStore(path).Save(new UserSettings { FloaterOpacity = opacity });

        var reloaded = new SettingsStore(path).Load();

        Assert.Equal(opacity, reloaded.FloaterOpacity);
    }

    [Fact]
    public void SettingsSave_AllowsBlankCodexModelButRequiresModelsForHttpServices()
    {
        Assert.False(SettingsWindow.RequiresExplicitModel(new AiServiceProfile { Provider = "codex", Model = "" }));
        Assert.True(SettingsWindow.RequiresExplicitModel(new AiServiceProfile { Provider = "deepseek", Model = "" }));
        Assert.True(SettingsWindow.RequiresExplicitModel(new AiServiceProfile { Provider = "custom-openai", Model = "" }));
    }

    [Fact]
    public void InterfaceLanguage_IsPersistedAndRemainsIndependentFromCorrectionLanguage()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        new SettingsStore(path).Save(new UserSettings { InterfaceLanguage = AppText.SimplifiedChinese, TargetLanguage = "fr" });

        var reloaded = new SettingsStore(path).Load();

        Assert.Equal(AppText.SimplifiedChinese, reloaded.InterfaceLanguage);
        Assert.Equal("fr", reloaded.TargetLanguage);
        Assert.Equal("设置", AppText.Get("Settings", reloaded.InterfaceLanguage));
        Assert.Equal("Untranslated fallback", AppText.Get("Untranslated fallback", reloaded.InterfaceLanguage));
    }

    [Fact]
    public void InterfaceLanguage_UnknownValueFallsBackToSystemPreference()
    {
        Assert.Equal(AppText.SystemLanguage, SettingsStore.Normalize(new UserSettings { InterfaceLanguage = "fr" }).InterfaceLanguage);
        Assert.True(AppText.IsSupported(AppText.SystemLanguage));
        Assert.True(AppText.IsSupported(AppText.SimplifiedChinese));
        Assert.True(AppText.IsSupported(AppText.English));
    }

    [Fact]
    public void CorrectionErrorLocalization_TranslatesKnownAppMessagesAndPreservesUnknownProviderMessages()
    {
        Assert.Equal("修正请求超时。", AppText.LocalizeCorrectionError("The correction request timed out.", AppText.SimplifiedChinese));
        Assert.Equal("The correction request timed out.", AppText.LocalizeCorrectionError("The correction request timed out.", AppText.English));
        const string providerMessage = "Provider returned an unexpected response: sample";
        Assert.Equal(providerMessage, AppText.LocalizeCorrectionError(providerMessage, AppText.SimplifiedChinese));
    }

    [Fact]
    public void SelectionReadErrors_AreAvailableInChineseResources()
    {
        Assert.Equal("所选文字已不可用，请重新选择后重试。", AppText.Get("The selected text is no longer available. Select it again and retry.", AppText.SimplifiedChinese));
        Assert.Equal("无法从此控件读取所选文字。", AppText.Get("The selected text could not be read from this control.", AppText.SimplifiedChinese));
    }

    [Fact]
    public void Load_HandlesNullServiceCollectionAndMissingFields()
    {
        using var directory = new TemporaryDirectory();
        var path = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(path, """
            {"AiServices":null,"TargetLanguage":null,"TonePreset":null,"Endpoint":null,"Model":null,"ProtectedApiKey":null,"UnknownFutureField":17}
            """);

        var loaded = new SettingsStore(path).Load();

        Assert.Equal("auto", loaded.TargetLanguage);
        Assert.Equal("default", loaded.TonePreset);
        var migrated = Assert.Single(loaded.AiServices);
        Assert.Equal("custom-openai", migrated.Provider);
        Assert.Equal("http://localhost:1234/v1/chat/completions", migrated.Endpoint);
        Assert.Equal("legacy-default", loaded.DefaultServiceId);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"GhostEdit-settings-tests-{Guid.NewGuid():N}");
        public TemporaryDirectory() => Directory.CreateDirectory(Path);
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
