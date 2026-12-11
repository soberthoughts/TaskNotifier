using System.Net.Http;

namespace TaskNotifier.Core;

/// <summary>Controlla periodicamente le issue assegnate: segnala task nuovi, chiusi e commenti nuovi, e salva la cronologia.</summary>
public sealed class TaskPoller(
    GiteaClient client,
    SeenStore seenStore,
    OpenIssuesStore openStore,
    CommentCountStore commentStore,
    HistoryStore historyStore,
    TimeSpan interval)
{
    public event Action<CheckResult>? CheckCompleted;
    public event Action<Exception>? Error;

    private string? _login; // utente del token: i suoi commenti non si notificano

    public async Task RunAsync(CancellationToken ct)
    {
        // null = primo avvio: i task già esistenti vengono registrati senza notificarli.
        var seen = await seenStore.LoadAsync(ct);
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                var current = await client.GetAssignedIssuesAsync(ct);
                var currentIds = current.Select(i => i.Id).ToHashSet();

                // Nuovi: mai visti prima.
                var known = seen ?? currentIds.ToHashSet();
                var fresh = current.Where(i => !known.Contains(i.Id)).ToList();

                // Chiusi: erano aperti all'ultimo controllo e ora non compaiono più tra gli aperti assegnati.
                // Potrebbero anche essere solo stati tolti da te: per questo chiedo lo stato reale a Gitea.
                var previousOpen = await openStore.LoadAsync(ct) ?? new List<GiteaIssue>();
                var closed = new List<GiteaIssue>();
                foreach (var old in previousOpen.Where(o => !currentIds.Contains(o.Id)))
                {
                    var state = await client.GetIssueStateAsync(old.Repository?.FullName ?? "", old.Number, ct);
                    if (state == "closed") closed.Add(old);
                }

                // Commenti nuovi: il numero di commenti è aumentato rispetto all'ultimo controllo.
                _login ??= (await client.GetCurrentUserAsync(ct)).Login;
                var previousCounts = await commentStore.LoadAsync(ct);
                var counts = new Dictionary<long, int>();
                var newComments = new List<NewComment>();
                foreach (var issue in current)
                {
                    counts[issue.Id] = issue.Comments;
                    if (previousCounts is null) continue; // primo avvio: nessuna notifica
                    if (!previousCounts.TryGetValue(issue.Id, out var before) || issue.Comments <= before) continue;

                    var delta = issue.Comments - before;
                    var all = await client.GetCommentsAsync(issue.Repository?.FullName ?? "", issue.Number, ct);
                    newComments.AddRange(all
                        .Skip(Math.Max(0, all.Count - delta))
                        .Where(c => !string.Equals(c.User?.Login, _login, StringComparison.OrdinalIgnoreCase))
                        .Select(c => new NewComment(issue, c)));
                }

                // Cronologia per i grafici. Prima di salvare lo stato: se fallisce, al giro dopo riprova.
                var now = DateTimeOffset.Now;
                var events = fresh.Select(i => ToEvent("opened", i, now))
                    .Concat(closed.Select(i => ToEvent("closed", i, now)))
                    .ToList();
                historyStore.Append(events, current.Count, now);

                known.UnionWith(currentIds);
                await seenStore.SaveAsync(known, ct);
                seen = known;
                await openStore.SaveAsync(current, ct);
                await commentStore.SaveAsync(counts, ct);

                CheckCompleted?.Invoke(new CheckResult(current, fresh, closed, newComments, now));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Rete assente, VPN spenta o timeout: lo segnalo come caso a parte, così la UI può spiegarlo.
                var error = ex is HttpRequestException or TaskCanceledException
                    ? new GiteaUnreachableException(ex)
                    : ex;
                Error?.Invoke(error); // non aggiorna lo stato: al prossimo giro riprova
            }
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private static HistoryEvent ToEvent(string kind, GiteaIssue issue, DateTimeOffset at) => new()
    {
        At = at,
        Kind = kind,
        Title = issue.Title,
        Repo = issue.Repository?.FullName ?? "",
        Url = issue.HtmlUrl,
    };
}
