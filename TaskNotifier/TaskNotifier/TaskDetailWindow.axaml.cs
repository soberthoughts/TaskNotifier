using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Controls;
using TaskNotifier.Core;

namespace TaskNotifier;

/// <summary>Riga della lista commenti già formattata per la vista.</summary>
public sealed record CommentItem(string Author, string Date, string Body);

/// <summary>Dettaglio di un task: numero, titolo, link e commenti. Si apre con il doppio clic.</summary>
public partial class TaskDetailWindow : Window
{
    private readonly ObservableCollection<CommentItem> _comments = new();
    private readonly AssignedTask _task;
    private readonly Func<string, long, Task<List<GiteaComment>>>? _loader;

    public TaskDetailWindow(AssignedTask task, Func<string, long, Task<List<GiteaComment>>>? loader)
    {
        InitializeComponent();

        _task = task;
        _loader = loader;

        Title = Loc.T("detail.title", task.Number);
        NumberText.Text = $"#{task.Number} · {task.Repo}";
        TitleText.Text = task.Title;
        UrlText.Text = task.Url;
        OpenButton.Content = Loc.T("detail.open");
        OpenButton.Click += (_, _) => OpenUrl(task.Url);
        LabelList.ItemsSource = task.Labels;
        CommentsTitle.Text = Loc.T("detail.comments");
        CommentList.ItemsSource = _comments;

        Opened += async (_, _) => await LoadCommentsAsync();
    }

    private async Task LoadCommentsAsync()
    {
        if (_loader is null) return;

        CommentsStatus.Text = Loc.T("detail.loading");
        try
        {
            var list = await _loader(_task.Repo, _task.Number);
            _comments.Clear();
            foreach (var c in list)
            {
                var author = c.User is null ? "?"
                    : string.IsNullOrWhiteSpace(c.User.FullName) ? c.User.Login : c.User.FullName;
                _comments.Add(new CommentItem(author, c.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), c.Body));
            }
            CommentsStatus.Text = list.Count == 0 ? Loc.T("detail.none") : "";
        }
        catch (Exception ex)
        {
            CommentsStatus.Text = Loc.T("detail.error",
                ex is GiteaUnreachableException ? Loc.T("error.unreachable") : ex.Message);
        }
    }

    private static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}
