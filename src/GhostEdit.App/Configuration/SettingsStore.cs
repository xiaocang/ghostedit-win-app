using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.IO;
using GhostEdit.Core.Configuration;
using GhostEdit.App.Localization;

namespace GhostEdit.App.Configuration;

public sealed record UserSettings
{
    public string Endpoint { get; init; } = "https://api.openai.com/v1/chat/completions";
    public string Model { get; init; } = "gpt-4o-mini";
    public string ProtectedApiKey { get; init; } = "";
    public uint HotkeyModifiers { get; init; } = HotkeyDefaults.ModControl | HotkeyDefaults.ModShift;
    public uint HotkeyVirtualKey { get; init; } = 0x47;
    public string TargetLanguage { get; init; } = "auto";
    public string InterfaceLanguage { get; init; } = AppText.SystemLanguage;
    public string TonePreset { get; init; } = "default";
    public bool LaunchAtStartup { get; init; }
    public bool PlaySoundOnSuccess { get; init; } = true;
    public bool NotifyOnSuccess { get; init; }
    public double FloaterOpacity { get; init; } = 0.10;
    public int RequestTimeoutSeconds { get; init; } = 30;
    public string CustomPrompt { get; init; } = "";
    public bool DiagnosticLogging { get; init; }
    public List<AiServiceProfile> AiServices { get; init; } = [];
    public string DefaultServiceId { get; init; } = "";

    public bool HasApiKey => !string.IsNullOrEmpty(ProtectedApiKey);
}

public static class HotkeyDefaults
{
    public const uint ModAlt = 0x0001;
    public const uint ModControl = 0x0002;
    public const uint ModShift = 0x0004;
    public const uint ModWin = 0x0008;
    public const uint ModNoRepeat = 0x4000;
}

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _filePath;

    public SettingsStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GhostEdit", "settings.json");
    }

    public UserSettings Load()
    {
        try
        {
            if (!File.Exists(_filePath)) return Normalize(MigrateLegacyService(new UserSettings()));
            var settings = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_filePath)) ?? new UserSettings();
            return Normalize(MigrateLegacyService(settings));
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return Normalize(MigrateLegacyService(new UserSettings()));
        }
    }

    public void Save(UserSettings settings)
    {
        settings = Normalize(MigrateLegacyService(settings));
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        var temp = _filePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temp, _filePath, overwrite: true);
    }

    public static UserSettings Normalize(UserSettings? settings)
    {
        settings ??= new UserSettings();
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var services = (settings.AiServices ?? [])
            .Where(s => s is not null && AiServiceCatalog.All.Any(d => string.Equals(d.Id, s.Provider, StringComparison.Ordinal)))
            .Select(NormalizeProfile)
            .Where(s => s is not null)
            .Cast<AiServiceProfile>()
            .Where(s => seenIds.Add(s.Id))
            .ToList();
        var requestedDefaultId = settings.DefaultServiceId ?? "";
        var defaultId = services.Any(s => s.Id == requestedDefaultId) ? requestedDefaultId : services.FirstOrDefault()?.Id ?? "";
        var language = settings.TargetLanguage ?? "auto";
        var tone = settings.TonePreset ?? "default";
        var interfaceLanguage = settings.InterfaceLanguage ?? AppText.SystemLanguage;
        return settings with
        {
        Endpoint = string.IsNullOrWhiteSpace(settings.Endpoint) ? AiServiceCatalog.Get("custom-openai").DefaultEndpoint : settings.Endpoint,
        Model = settings.Model ?? "",
        ProtectedApiKey = settings.ProtectedApiKey ?? "",
        TargetLanguage = SettingsOptions.Languages.ContainsKey(language) ? language : "auto",
        TonePreset = SettingsOptions.TonePresets.ContainsKey(tone) ? tone : "default",
        InterfaceLanguage = AppText.IsSupported(interfaceLanguage) ? interfaceLanguage : AppText.SystemLanguage,
        FloaterOpacity = double.IsFinite(settings.FloaterOpacity) ? Math.Clamp(settings.FloaterOpacity, 0.10, 1.0) : 0.10,
        RequestTimeoutSeconds = Math.Clamp(settings.RequestTimeoutSeconds, 10, 120),
        CustomPrompt = (settings.CustomPrompt ?? "").Trim(),
        AiServices = services,
        DefaultServiceId = defaultId,
        };
    }

    private static AiServiceProfile? NormalizeProfile(AiServiceProfile? profile)
    {
        if (profile is null) return null;
        var provider = profile.Provider ?? "";
        var definition = AiServiceCatalog.All.FirstOrDefault(d => d.Id == provider);
        if (definition is null) return null;
        return profile with
        {
            Id = string.IsNullOrWhiteSpace(profile.Id) ? Guid.NewGuid().ToString("N") : profile.Id,
            Provider = definition.Id,
            Name = string.IsNullOrWhiteSpace(profile.Name) ? definition.Name : profile.Name,
            Endpoint = string.IsNullOrWhiteSpace(profile.Endpoint) ? definition.DefaultEndpoint : profile.Endpoint,
            Model = profile.Model ?? definition.DefaultModel,
            ProtectedApiKey = profile.ProtectedApiKey ?? "",
            ExecutablePath = profile.ExecutablePath ?? "",
        };
    }

    private static UserSettings MigrateLegacyService(UserSettings settings)
    {
        if (settings.AiServices is { Count: > 0 }) return settings;
        return settings with
        {
            AiServices = [new AiServiceProfile
            {
                Id = "legacy-default",
                Provider = "custom-openai",
                Name = "Custom OpenAI-compatible",
                Endpoint = string.IsNullOrWhiteSpace(settings.Endpoint) ? AiServiceCatalog.Get("custom-openai").DefaultEndpoint : settings.Endpoint,
                Model = settings.Model ?? "",
                ProtectedApiKey = settings.ProtectedApiKey ?? "",
            }],
            DefaultServiceId = "legacy-default",
            ProtectedApiKey = "",
        };
    }

    public AiServiceProfile WithServiceApiKey(AiServiceProfile profile, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return profile;
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(apiKey), null, DataProtectionScope.CurrentUser);
        return profile with { ProtectedApiKey = Convert.ToBase64String(bytes) };
    }

    public string ReadServiceApiKey(AiServiceProfile profile)
    {
        if (string.IsNullOrEmpty(profile.ProtectedApiKey)) return "";
        try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(profile.ProtectedApiKey), null, DataProtectionScope.CurrentUser)); }
        catch (CryptographicException) { return ""; }
        catch (FormatException) { return ""; }
    }

    public UserSettings WithApiKey(UserSettings settings, string apiKey)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return settings;
        var protectedBytes = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(apiKey), optionalEntropy: null, DataProtectionScope.CurrentUser);
        return settings with { ProtectedApiKey = Convert.ToBase64String(protectedBytes) };
    }

    public string ReadApiKey(UserSettings settings)
    {
        if (!settings.HasApiKey) return "";
        try
        {
            var bytes = ProtectedData.Unprotect(
                Convert.FromBase64String(settings.ProtectedApiKey), optionalEntropy: null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (CryptographicException)
        {
            return "";
        }
        catch (FormatException)
        {
            return "";
        }
    }
}

public static class SettingsOptions
{
    public static readonly IReadOnlyDictionary<string, string> Languages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["auto"] = "Auto-detect", ["en"] = "English", ["es"] = "Spanish", ["fr"] = "French",
        ["de"] = "German", ["it"] = "Italian", ["pt"] = "Portuguese", ["nl"] = "Dutch",
        ["ja"] = "Japanese", ["ko"] = "Korean", ["zh"] = "Chinese", ["ar"] = "Arabic",
        ["hi"] = "Hindi", ["ru"] = "Russian", ["pl"] = "Polish", ["sv"] = "Swedish",
        ["da"] = "Danish", ["no"] = "Norwegian", ["fi"] = "Finnish", ["tr"] = "Turkish",
        ["th"] = "Thai", ["vi"] = "Vietnamese", ["id"] = "Indonesian", ["ms"] = "Malay",
        ["uk"] = "Ukrainian", ["cs"] = "Czech", ["ro"] = "Romanian", ["hu"] = "Hungarian",
        ["el"] = "Greek", ["he"] = "Hebrew",
    };

    public static readonly IReadOnlyDictionary<string, string> TonePresets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["default"] = "Keep writer's tone", ["casual"] = "Casual", ["professional"] = "Professional",
        ["academic"] = "Academic", ["slack"] = "Slack",
    };
}
