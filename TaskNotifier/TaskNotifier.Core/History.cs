using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskNotifier.Core;

/// <summary>Evento della cronologia: un task apparso o chiuso.</summary>
public sealed class HistoryEvent
{
    [JsonPropertyName("at")] public DateTimeOffset At { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = ""; // "opened" | "closed"
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("repo")] public string Repo { get; set; } = "";
    [JsonPropertyName("url")] public string Url { get; set; } = "";
}

/// <summary>Numero di task aperti assegnati in un dato controllo.</summary>
public sealed class OpenSnapshot
{
    [JsonPropertyName("at")] public DateTimeOffset At { get; set; }
    [JsonPropertyName("open")] public int Open { get; set; }
}

public sealed class HistoryData
{
    [JsonPropertyName("events")] public List<HistoryEvent> Events { get; set; } = new();
    [JsonPropertyName("snapshots")] public List<OpenSnapshot> Snapshots { get; set; } = new();
}

/// <summary>Persiste la cronologia per i grafici (eventi 90 giorni, conteggi 30 giorni).</summary>
public sealed class HistoryStore(string path)
{
    public HistoryData Load()
    {
        if (!File.Exists(path)) return new HistoryData();
        try
        {
            return JsonSerializer.Deserialize<HistoryData>(File.ReadAllText(path)) ?? new HistoryData();
        }
        catch (JsonException)
        {
            return new HistoryData();
        }
    }

    public void Append(IEnumerable<HistoryEvent> events, int openCount, DateTimeOffset at)
    {
        var data = Load();
        data.Events.AddRange(events);
        data.Snapshots.Add(new OpenSnapshot { At = at, Open = openCount });

        data.Events.RemoveAll(e => e.At < at.AddDays(-90));
        data.Snapshots.RemoveAll(s => s.At < at.AddDays(-30));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data));
        File.Move(tmp, path, overwrite: true);
    }
}
