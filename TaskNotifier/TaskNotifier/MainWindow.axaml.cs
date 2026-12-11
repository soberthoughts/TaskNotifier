using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Controls.Shapes;
using Avalonia.Platform;
using TaskNotifier.Core;

namespace TaskNotifier;

public enum AppView { Tasks, Charts, Token }

public partial class MainWindow : Window
{
    private static readonly IBrush ErrorBrush = new SolidColorBrush(Color.Parse("#FF6B6B"));

    private readonly ObservableCollection<AssignedTask> _items = new();
    private readonly IBrush _defaultStatusBrush;
    private AppView _currentView = AppView.Tasks;
    private bool _tokenFirstRun;
    private bool _ready; // false durante la costruzione: il menu lingua non deve salvare nulla
    private DateTimeOffset? _lastCheck;

    /// <summary>Quando true la chiusura è reale (uscita dall'app); altrimenti nasconde nella tray.</summary>
    public bool AllowClose { get; set; }

    /// <summary>Carica i commenti di una issue (repository, numero); usato dalla finestra dettaglio.</summary>
    public Func<string, long, Task<List<GiteaComment>>>? CommentLoader { get; set; }

    /// <summary>Token inserito nella schermata Token.</summary>
    public event Action<string>? TokenSubmitted;

    /// <summary>Lingua cambiata dalla schermata Token o dal tasto lingua.</summary>
    public event Action? LanguageChanged;

    public MainWindow()
    {
        InitializeComponent();

        Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://TaskNotifier/Assets/ico.png")));
        TaskList.ItemsSource = _items;
        _defaultStatusBrush = StatusText.Foreground ?? Brushes.Gray;

        NavTasks.Click += (_, _) => ShowView(AppView.Tasks);
        NavCharts.Click += (_, _) => ShowView(AppView.Charts);
        NavToken.Click += (_, _) => ShowTokenSetup(firstRun: false);

        SaveTokenButton.Click += (_, _) => SubmitToken();
        TokenBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) SubmitToken();
        };

        foreach (var (code, name) in Loc.Languages)
            LangCombo.Items.Add(new ComboBoxItem { Content = name, Tag = code });
        LangCombo.SelectedIndex = Array.FindIndex(Loc.Languages, l => l.Code == Loc.Current);
        LangCombo.SelectionChanged += (_, _) => OnLanguageSelected();
        LangButton.Click += (_, _) => CycleLanguage();

        // Barra del titolo stile macOS.
        BtnClose.Click += (_, _) => Close(); // con AllowClose falso la finestra va nella tray
        BtnMinimize.Click += (_, _) => WindowState = WindowState.Minimized;
        BtnMaximize.Click += (_, _) => ToggleMaximize();
        TitleBar.PointerPressed += OnTitleBarPressed;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty) UpdateMaximizeIcon();
        };

        // Doppio clic su un task: apre la finestra con dettagli e commenti.
        // Il task è quello sotto il puntatore (DataContext della riga), anche se la selezione non è ancora cambiata.
        TaskList.AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (e.ClickCount == 2 && e.Source is Control row && row.DataContext is AssignedTask task)
                new TaskDetailWindow(task, CommentLoader).Show(this);
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);

        Closing += (_, e) =>
        {
            if (!AllowClose)
            {
                e.Cancel = true;
                Hide();
            }
        };

        ApplyLocalization();
        _ready = true;
    }

    /// <summary>Mostra un errore nella barra di stato.</summary>
    public void SetStatus(string text)
    {
        StatusText.Text = text;
        StatusText.Foreground = ErrorBrush;
    }

    /// <summary>Mostra in alto un avviso di connessione (Gitea irraggiungibile, token errato...).</summary>
    public void ShowConnectionError(string text)
    {
        ConnectionText.Text = text;
        ConnectionBanner.IsVisible = true;
        StatusText.Text = text;
        StatusText.Foreground = ErrorBrush;
    }

    public void ShowTasks(IEnumerable<GiteaIssue> issues, DateTimeOffset at)
    {
        _items.Clear();
        foreach (var i in issues)
        {
            var labels = i.Labels.Select(l => new TaskLabel(l.Name, LabelBrush(l.Color))).ToList();
            _items.Add(new AssignedTask(i.Title, i.Repository?.FullName ?? "", i.HtmlUrl, i.Number, labels));
        }

        ConnectionBanner.IsVisible = false; // la connessione funziona di nuovo
        _lastCheck = at;
        var count = _items.Count;
        EmptyPanel.IsVisible = count == 0;
        KpiOpen.Text = count.ToString();
        KpiOpenNote.Text = Loc.T("kpi.lastCheck", at.ToString("HH:mm"));
        UpdateSummary();

        StatusText.Text = Loc.T("status.hint");
        StatusText.Foreground = _defaultStatusBrush;
    }

    /// <summary>Aggiorna indicatori e grafici con la cronologia salvata.</summary>
    public void ShowHistory(HistoryData history)
    {
        var now = DateTimeOffset.Now;
        var weekAgo = now.AddDays(-7);

        KpiNew.Text = history.Events.Count(e => e.Kind == "opened" && e.At >= weekAgo).ToString();
        KpiClosed.Text = history.Events.Count(e => e.Kind == "closed" && e.At >= weekAgo).ToString();

        // Andamento dei task aperti (ultimi 14 giorni).
        var snapshots = history.Snapshots
            .Where(s => s.At >= now.AddDays(-14))
            .OrderBy(s => s.At)
            .ToList();
        OpenChart.SetData(
            snapshots.Select(s => (double)s.Open).ToArray(),
            snapshots.Select(s => s.At.ToLocalTime().ToString("dd/MM HH:mm")).ToArray());

        // Aperti e chiusi per giorno (ultimi 14 giorni).
        var today = now.ToLocalTime().Date;
        var days = new List<DayCount>();
        for (var offset = -13; offset <= 0; offset++)
        {
            var day = today.AddDays(offset);
            var opened = history.Events.Count(e => e.Kind == "opened" && e.At.ToLocalTime().Date == day);
            var closed = history.Events.Count(e => e.Kind == "closed" && e.At.ToLocalTime().Date == day);
            days.Add(new DayCount(day.ToString("dd/MM"), opened, closed));
        }
        DailyChart.SetData(days);
    }

    /// <summary>Mostra la schermata Token. Al primo avvio è obbligatoria e spiega cosa fare.</summary>
    public void ShowTokenSetup(bool firstRun)
    {
        _tokenFirstRun = firstRun;
        TokenMessage.Text = "";
        TokenMessage.Foreground = _defaultStatusBrush;
        ApplyTokenTexts();
        ShowView(AppView.Token);
    }

    /// <summary>Mostra una delle tre viste e aggiorna la barra laterale e il titolo.</summary>
    public void ShowView(AppView view)
    {
        _currentView = view;
        TasksView.IsVisible = view == AppView.Tasks;
        ChartsView.IsVisible = view == AppView.Charts;
        TokenView.IsVisible = view == AppView.Token;
        ViewTitle.Text = ViewName(view);

        SetActive(NavTasks, view == AppView.Tasks);
        SetActive(NavCharts, view == AppView.Charts);
        SetActive(NavToken, view == AppView.Token);
    }

    /// <summary>Applica i testi nella lingua corrente a tutta la finestra.</summary>
    private void ApplyLocalization()
    {
        NavTasksLabel.Text = Loc.T("nav.tasks");
        NavChartsLabel.Text = Loc.T("nav.charts");
        NavTokenLabel.Text = Loc.T("nav.token");
        ToolTip.SetTip(NavTasks, Loc.T("nav.tasks"));
        ToolTip.SetTip(NavCharts, Loc.T("nav.charts"));
        ToolTip.SetTip(NavToken, Loc.T("nav.token"));

        TasksTitle.Text = Loc.T("tasks.title");
        EmptyTitle.Text = Loc.T("empty.title");
        EmptyText.Text = Loc.T("empty.text");

        KpiOpenLabel.Text = Loc.T("kpi.open");
        KpiNewLabel.Text = Loc.T("kpi.new7");
        KpiClosedLabel.Text = Loc.T("kpi.closed7");
        ChartOpenTitle.Text = Loc.T("chart.openOverTime");
        ChartDailyTitle.Text = Loc.T("chart.dailyTitle");
        LegendOpened.Text = Loc.T("legend.opened");
        LegendClosed.Text = Loc.T("legend.closed");
        OpenChart.InvalidateVisual();
        DailyChart.InvalidateVisual();

        LangLabel.Text = Loc.T("lang.label");
        LangCode.Text = Loc.Current.ToUpperInvariant();
        ToolTip.SetTip(LangButton, Loc.T("lang.label"));
        TokenBox.Watermark = Loc.T("token.watermark");
        SaveTokenButton.Content = Loc.T("token.save");
        TutTitle.Text = Loc.T("token.tut.title");
        TutS1.Text = Loc.T("token.tut.s1", AppSettings.GiteaBaseUrl);
        TutS2.Text = Loc.T("token.tut.s2");
        TutS3.Text = Loc.T("token.tut.s3");
        TutS4.Text = Loc.T("token.tut.s4");
        TutS5.Text = Loc.T("token.tut.s5");
        TutNote.Text = Loc.T("token.tut.note");
        ApplyTokenTexts();

        if (_lastCheck is { } at) KpiOpenNote.Text = Loc.T("kpi.lastCheck", at.ToString("HH:mm"));
        UpdateSummary();
        ViewTitle.Text = ViewName(_currentView);
        if (StatusText.Foreground == _defaultStatusBrush) StatusText.Text = Loc.T("status.hint");
    }

    private void ApplyTokenTexts()
    {
        TokenTitle.Text = _tokenFirstRun ? Loc.T("token.welcome") : Loc.T("view.token");
        TokenHint.Text = _tokenFirstRun ? Loc.T("token.hintFirst") : Loc.T("token.hintChange");
    }

    private void UpdateSummary()
    {
        var count = _items.Count;
        SummaryText.Text = _lastCheck is null ? Loc.T("summary.waiting")
            : count == 0 ? Loc.T("summary.none")
            : Loc.T("summary.count", count);
    }

    private static string ViewName(AppView view) => view switch
    {
        AppView.Tasks => Loc.T("view.tasks"),
        AppView.Charts => Loc.T("view.charts"),
        _ => Loc.T("view.token"),
    };

    /// <summary>Passa alla lingua successiva (it → en → sq → it).</summary>
    private void CycleLanguage()
    {
        var index = Array.FindIndex(Loc.Languages, l => l.Code == Loc.Current);
        LangCombo.SelectedIndex = (index + 1) % Loc.Languages.Length; // scatena OnLanguageSelected
    }

    private void OnLanguageSelected()
    {
        if (!_ready) return;
        if (LangCombo.SelectedItem is not ComboBoxItem item || item.Tag is not string code) return;
        if (code == Loc.Current) return;

        Loc.SetLanguage(code);
        Loc.Save();
        ApplyLocalization();
        LanguageChanged?.Invoke();
    }

    private void SubmitToken()
    {
        var token = TokenBox.Text?.Trim();
        if (string.IsNullOrEmpty(token))
        {
            TokenMessage.Text = Loc.T("token.empty");
            TokenMessage.Foreground = ErrorBrush;
            return;
        }

        TokenBox.Text = "";
        TokenSubmitted?.Invoke(token);
    }

    /// <summary>Trascina la finestra dalla barra del titolo; doppio clic = ingrandisci/ripristina.</summary>
    private void OnTitleBarPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is Button) return; // i pulsanti semaforo gestiscono il proprio clic

        if (e.ClickCount == 2)
            ToggleMaximize();
        else if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    /// <summary>Icona del pulsante centrale: quadrato se la finestra è normale, due quadrati se è massimizzata.</summary>
    private void UpdateMaximizeIcon()
    {
        MaxIcon.Data = Geometry.Parse(WindowState == WindowState.Maximized
            ? "M2.5,0.5 H9.5 V7.5 M0.5,2.5 H7.5 V9.5 H0.5 Z"
            : "M0.5,0.5 H9.5 V9.5 H0.5 Z");
    }

    /// <summary>Colore dell'etichetta Gitea reso semitrasparente, così il testo resta leggibile sul fondo scuro.</summary>
    public static IBrush LabelBrush(string hex)
    {
        try
        {
            var color = Color.Parse(hex.StartsWith('#') ? hex : "#" + hex);
            return new SolidColorBrush(Color.FromArgb(120, color.R, color.G, color.B));
        }
        catch (FormatException)
        {
            return new SolidColorBrush(Color.FromArgb(120, 0x4C, 0x8D, 0xFF));
        }
    }

    private static void SetActive(Button button, bool active)
    {
        if (active && !button.Classes.Contains("active")) button.Classes.Add("active");
        if (!active) button.Classes.Remove("active");
    }

    private static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}

/// <summary>Tag di un task: nome e colore di sfondo già pronto.</summary>
public sealed record TaskLabel(string Name, IBrush Background);

public sealed record AssignedTask(string Title, string Repo, string Url, long Number, IReadOnlyList<TaskLabel> Labels);
