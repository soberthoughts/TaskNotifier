namespace TaskNotifier.Core;

public static class AppSettings
{
    /// <summary>Base URL del tuo Gitea (modifica qui se cambia).</summary>
    /// <summary>Base URL del tuo Gitea: si imposta in LocalConfig.cs (vedi LocalConfig.example.cs).</summary>
    public const string GiteaBaseUrl = LocalConfig.GiteaBaseUrl;

    public static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(10);

    public static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TaskNotifier");

    /// <summary>token.json accanto all'eseguibile (cartella di output del progetto).</summary>
    public static string TokenFile => Path.Combine(AppContext.BaseDirectory, "token.json");
    public static string SeenFile => Path.Combine(DataDir, "seen.json");
    public static string OpenFile => Path.Combine(DataDir, "open.json");
    public static string HistoryFile => Path.Combine(DataDir, "history.json");
    public static string SettingsFile => Path.Combine(DataDir, "settings.json");
    public static string CommentsFile => Path.Combine(DataDir, "comments.json");
}
