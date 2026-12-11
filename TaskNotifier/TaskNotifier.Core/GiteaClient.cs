using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace TaskNotifier.Core;

public sealed class GiteaClient : IDisposable
{
    private readonly HttpClient _http;

    public GiteaClient(string baseUrl, string token)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            // Senza VPN la connessione può restare appesa: dopo 15 secondi si segnala il problema.
            Timeout = TimeSpan.FromSeconds(15),
        };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("token", token);
    }

    /// <summary>Issue aperte assegnate all'utente del token, su tutti i repository.</summary>
    public async Task<List<GiteaIssue>> GetAssignedIssuesAsync(CancellationToken ct)
    {
        const string url = "api/v1/repos/issues/search?assigned=true&state=open&type=issues&limit=50";
        return await _http.GetFromJsonAsync<List<GiteaIssue>>(url, ct) ?? new List<GiteaIssue>();
    }

    /// <summary>Stato di una issue ("open" / "closed"), o null se non esiste più.</summary>
    public async Task<string?> GetIssueStateAsync(string repoFullName, long number, CancellationToken ct)
    {
        using var response = await _http.GetAsync($"api/v1/repos/{repoFullName}/issues/{number}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var issue = await response.Content.ReadFromJsonAsync<GiteaIssue>(cancellationToken: ct);
        return issue?.State;
    }

    /// <summary>Utente proprietario del token.</summary>
    public async Task<GiteaUser> GetCurrentUserAsync(CancellationToken ct) =>
        await _http.GetFromJsonAsync<GiteaUser>("api/v1/user", ct) ?? new GiteaUser();

    /// <summary>Commenti di una issue, dal più vecchio al più recente.</summary>
    public async Task<List<GiteaComment>> GetCommentsAsync(string repoFullName, long number, CancellationToken ct) =>
        await _http.GetFromJsonAsync<List<GiteaComment>>(
            $"api/v1/repos/{repoFullName}/issues/{number}/comments?limit=100", ct) ?? new List<GiteaComment>();

    public void Dispose() => _http.Dispose();
}
