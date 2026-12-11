using System.Text.Json.Serialization;

namespace TaskNotifier.Core;

/// <summary>Issue restituita da GET /api/v1/repos/issues/search (e da GET /repos/{owner}/{repo}/issues/{n}).</summary>
public sealed class GiteaIssue
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("number")] public long Number { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("state")] public string State { get; set; } = "";
    [JsonPropertyName("comments")] public int Comments { get; set; }
    [JsonPropertyName("labels")] public List<GiteaLabel> Labels { get; set; } = new();
    [JsonPropertyName("repository")] public GiteaRepository? Repository { get; set; }
}

/// <summary>Etichetta (tag) di una issue. Il colore è esadecimale, con o senza '#'.</summary>
public sealed class GiteaLabel
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("color")] public string Color { get; set; } = "";
}

public sealed class GiteaRepository
{
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
}

public sealed class GiteaUser
{
    [JsonPropertyName("login")] public string Login { get; set; } = "";
    [JsonPropertyName("full_name")] public string FullName { get; set; } = "";
}

/// <summary>Commento di una issue (GET /repos/{owner}/{repo}/issues/{n}/comments).</summary>
public sealed class GiteaComment
{
    [JsonPropertyName("id")] public long Id { get; set; }
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("html_url")] public string HtmlUrl { get; set; } = "";
    [JsonPropertyName("created_at")] public DateTimeOffset CreatedAt { get; set; }
    [JsonPropertyName("user")] public GiteaUser? User { get; set; }
}

public sealed record NewComment(GiteaIssue Issue, GiteaComment Comment);

public sealed record CheckResult(
    IReadOnlyList<GiteaIssue> All,
    IReadOnlyList<GiteaIssue> New,
    IReadOnlyList<GiteaIssue> Closed,
    IReadOnlyList<NewComment> NewComments,
    DateTimeOffset At);
