using System.Text.Json;
using Avalonia.Platform;
using TaskNotifier.Core;

namespace TaskNotifier;

/// <summary>Testi dell'interfaccia in più lingue, letti da Assets/lang/{codice}.json.</summary>
public static class Loc
{
    public const string DefaultLanguage = "it";

    public static readonly (string Code, string Name)[] Languages =
    {
        ("it", "Italiano"),
        ("en", "English"),
        ("sq", "Shqip"),
        ("es", "Español"),
    };

    private static readonly Dictionary<string, string> Fallback = ReadFile(DefaultLanguage);
    private static Dictionary<string, string> _current = Fallback;

    public static string Current { get; private set; } = DefaultLanguage;

    public static void SetLanguage(string code)
    {
        if (!Languages.Any(l => l.Code == code)) code = DefaultLanguage;
        Current = code;
        _current = code == DefaultLanguage ? Fallback : ReadFile(code);
    }

    /// <summary>Testo per la chiave nella lingua corrente; se manca, quello italiano.</summary>
    public static string T(string key) =>
        _current.TryGetValue(key, out var text) ? text
        : Fallback.TryGetValue(key, out var fallback) ? fallback
        : key;

    /// <summary>Testo con segnaposto {0}, {1}...</summary>
    public static string T(string key, params object[] args) => string.Format(T(key), args);

    /// <summary>Lingua salvata dall'ultima volta, o null.</summary>
    public static string? LoadSaved()
    {
        try
        {
            if (!File.Exists(AppSettings.SettingsFile)) return null;
            var settings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(AppSettings.SettingsFile));
            return settings is not null && settings.TryGetValue("language", out var code) ? code : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static void Save()
    {
        var path = AppSettings.SettingsFile;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, string> { ["language"] = Current }));
    }

    private static Dictionary<string, string> ReadFile(string code)
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri($"avares://TaskNotifier/Assets/lang/{code}.json"));
            return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new Dictionary<string, string>();
        }
        catch (Exception)
        {
            return new Dictionary<string, string>();
        }
    }
}
