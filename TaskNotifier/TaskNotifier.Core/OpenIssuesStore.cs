using System.Text.Json;

namespace TaskNotifier.Core;

/// <summary>Persiste le issue assegnate viste aperte all'ultimo controllo (per rilevare le chiusure).</summary>
public sealed class OpenIssuesStore(string path)
{
    /// <summary>Restituisce null se il file non esiste (primo avvio).</summary>
    public async Task<List<GiteaIssue>?> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(path)) return null;
        await using var fs = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<GiteaIssue>>(fs, cancellationToken: ct)
               ?? new List<GiteaIssue>();
    }

    public async Task SaveAsync(IEnumerable<GiteaIssue> issues, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        await using (var fs = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(fs, issues.ToList(), cancellationToken: ct);
        }
        File.Move(tmp, path, overwrite: true);
    }
}
