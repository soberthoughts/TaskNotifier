using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskNotifier.Core;

/// <summary>
/// Salva il token Gitea in un file JSON. Il valore è cifrato con DPAPI (legato all'utente Windows corrente),
/// quindi nel file non c'è mai il token in chiaro.
/// </summary>
public static class TokenProtector
{
    public sealed class TokenFile
    {
        [JsonPropertyName("token")] public string Token { get; set; } = ""; // base64 del blob cifrato
    }

    public static void Save(string path, string token)
    {
        var encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser);
        var json = JsonSerializer.Serialize(
            new TokenFile { Token = Convert.ToBase64String(encrypted) },
            new JsonSerializerOptions { WriteIndented = true });

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }

    /// <summary>Restituisce il token, o null se il file non esiste o non è leggibile.</summary>
    public static string? Load(string path)
    {
        if (!File.Exists(path)) return null;

        try
        {
            var file = JsonSerializer.Deserialize<TokenFile>(File.ReadAllText(path));
            if (file is null || string.IsNullOrEmpty(file.Token)) return null;

            var bytes = ProtectedData.Unprotect(Convert.FromBase64String(file.Token), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or CryptographicException)
        {
            return null;
        }
    }
}
