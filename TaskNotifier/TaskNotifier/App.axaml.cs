using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using TaskNotifier.Core;

namespace TaskNotifier;

public partial class App : Application
{
    private MainWindow? _window;
    private CancellationTokenSource? _cts;
    private HistoryStore? _history;
    private NativeMenuItem? _openItem;
    private NativeMenuItem? _exitItem;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Chiudere la finestra non termina l'app: resta nella tray.
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            Loc.SetLanguage(Loc.LoadSaved() ?? Loc.DefaultLanguage);

            _window = new MainWindow();
            desktop.MainWindow = _window;
            _window.TokenSubmitted += SaveTokenAndStart;
            _window.LanguageChanged += UpdateTrayTexts;

            SetupTray(desktop);

            var token = TokenProtector.Load(AppSettings.TokenFile);
            if (string.IsNullOrWhiteSpace(token))
                _window.ShowTokenSetup(firstRun: true); // primo avvio: chiede il token
            else
                StartPolling(token);

            desktop.ShutdownRequested += (_, _) => _cts?.Cancel();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void SetupTray(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _openItem = new NativeMenuItem(Loc.T("tray.open"));
        _openItem.Click += (_, _) =>
        {
            _window!.Show();
            _window.Activate();
        };

        _exitItem = new NativeMenuItem(Loc.T("tray.exit"));
        _exitItem.Click += (_, _) =>
        {
            _window!.AllowClose = true;
            desktop.Shutdown();
        };

        var menu = new NativeMenu();
        menu.Items.Add(_openItem);
        menu.Items.Add(_exitItem);

        var icon = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://TaskNotifier/Assets/ico.png"))),
            ToolTipText = "Task Gitea",
            Menu = menu,
        };
        icon.Clicked += (_, _) =>
        {
            _window!.Show();
            _window.Activate();
        };

        TrayIcon.SetIcons(this, new TrayIcons { icon });
    }

    private void UpdateTrayTexts()
    {
        if (_openItem is not null) _openItem.Header = Loc.T("tray.open");
        if (_exitItem is not null) _exitItem.Header = Loc.T("tray.exit");
    }

    /// <summary>Chiamato dalla schermata Token: salva il token cifrato e riavvia il controllo.</summary>
    private void SaveTokenAndStart(string token)
    {
        TokenProtector.Save(AppSettings.TokenFile, token);
        StartPolling(token);
        _window!.ShowView(AppView.Tasks);
    }

    /// <summary>Ferma il controllo precedente (se c'è) e avvia quello con il token indicato.</summary>
    private void StartPolling(string token)
    {
        _cts?.Cancel();

        var client = new GiteaClient(AppSettings.GiteaBaseUrl, token);
        _history ??= new HistoryStore(AppSettings.HistoryFile);
        var poller = new TaskPoller(
            client,
            new SeenStore(AppSettings.SeenFile),
            new OpenIssuesStore(AppSettings.OpenFile),
            new CommentCountStore(AppSettings.CommentsFile),
            _history,
            AppSettings.PollInterval);

        poller.CheckCompleted += result => Dispatcher.UIThread.Post(() => OnCheckCompleted(result));
        poller.Error += ex => Dispatcher.UIThread.Post(() => _window!.ShowConnectionError(
            ex is GiteaUnreachableException ? Loc.T("error.unreachable") : Loc.T("error.check", ex.Message)));

        // La finestra dettaglio carica i commenti con lo stesso client.
        _window!.CommentLoader = (repo, number) => client.GetCommentsAsync(repo, number, CancellationToken.None);

        _cts = new CancellationTokenSource();
        _ = Task.Run(() => poller.RunAsync(_cts.Token));
    }

    private void OnCheckCompleted(CheckResult result)
    {
        _window!.ShowTasks(result.All, result.At);
        _window.ShowHistory(_history!.Load());

        foreach (var issue in result.New)
            ToastNotifier.Show(Loc.T("toast.new"), $"#{issue.Number} {issue.Title}", issue.Repository?.FullName ?? "");

        foreach (var issue in result.Closed)
            ToastNotifier.Show(Loc.T("toast.closed"), $"#{issue.Number} {issue.Title}", issue.Repository?.FullName ?? "");


        // Commento: il testo è la riga principale, il riferimento sta sotto.
        foreach (var item in result.NewComments)
            ToastNotifier.Show(
                Loc.T("toast.comment", item.Comment.User?.FullName is { Length: > 0 } name ? name : item.Comment.User?.Login ?? "?"),
                Snippet(item.Comment.Body),
                $"#{item.Issue.Number} {item.Issue.Title} · {item.Issue.Repository?.FullName}");
    }

    /// <summary>Testo del commento su una riga, accorciato per la notifica.</summary>
    private static string Snippet(string text)
    {
        var oneLine = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return oneLine.Length <= 120 ? oneLine : oneLine[..120] + "…";
    }
}
