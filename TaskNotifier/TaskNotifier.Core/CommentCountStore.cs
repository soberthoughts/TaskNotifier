using System.Text.Json;

namespace TaskNotifier.Core;

/// <summary>Numero di commenti visto per ogni issue aperta (id issue → commenti).</summary>
public sealed class CommentCountStore(string path)
{
    /// <summary>Restituisce null se il file non esiste (primo avvio).</summary>
    public async Task<Dictionary<long, int>?> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(path)) return null;
        await using var fs = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<Dictionary<long, int>>(fs, cancellationToken: ct)
               ?? new Dictionary<long, int>();
    }

    public async Task SaveAsync(IReadOnlyDictionary<long, int> counts, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        await using (var fs = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(fs, counts, cancellationToken: ct);
        }
        File.Move(tmp, path, overwrite: true);
    }
}
