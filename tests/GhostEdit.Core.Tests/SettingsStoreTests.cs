using GhostEdit.App.Configuration;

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
        Assert.Empty(normalized.AiServices);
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
