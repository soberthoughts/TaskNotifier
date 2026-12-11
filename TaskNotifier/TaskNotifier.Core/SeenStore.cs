using System.Text.Json;

namespace TaskNotifier.Core;

/// <summary>Persiste gli ID delle issue già viste.</summary>
public sealed class SeenStore(string path)
{
    /// <summary>Restituisce null se il file non esiste (primo avvio).</summary>
    public async Task<HashSet<long>?> LoadAsync(CancellationToken ct)
    {
        if (!File.Exists(path)) return null;
        await using var fs = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<HashSet<long>>(fs, cancellationToken: ct)
               ?? new HashSet<long>();
    }

    public async Task SaveAsync(IEnumerable<long> ids, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        await using (var fs = File.Create(tmp))
        {
            await JsonSerializer.SerializeAsync(fs, ids.ToList(), cancellationToken: ct);
        }
        File.Move(tmp, path, overwrite: true);
    }
}
