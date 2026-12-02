using System.IO;
using System.Windows;
using System.Windows.Controls;
using MediaRenamer.Services;
using Microsoft.Win32;

namespace MediaRenamer;

public partial class OrganizePanel : UserControl
{
    AppSettings _settings = new();
    Action<string>? _status;
    Action<RenameBatch>? _applied;
    Func<string>? _undo;
    Action<AppSettings>? _saveSettings;

    List<OrganizeItem> _plan = new();
    bool _busy;

    public OrganizePanel()
    {
        InitializeComponent();
    }

    public void Open(AppSettings settings, Action<string> status, Action<RenameBatch> applied,
        Func<string> undo, Action<AppSettings> saveSettings)
    {
        _settings = settings;
        _status = status;
        _applied = applied;
        _undo = undo;
        _saveSettings = saveSettings;

        if (string.IsNullOrWhiteSpace(RootBox.Text))
            RootBox.Text = !string.IsNullOrWhiteSpace(settings.OrganizeRoot)
                ? settings.OrganizeRoot
                : settings.OutputFolder;

        BucketsCheck.IsChecked = settings.OrganizeBuckets;
        RenameFilesCheck.IsChecked = settings.OrganizeRenameFiles;
        RenameFoldersCheck.IsChecked = settings.OrganizeRenameFolders;
        ScopeCombo.SelectedIndex = settings.OrganizeScope switch
        {
            "movies" => 1,
            "tv" => 2,
            _ => 0
        };

        if (_plan.Count == 0 && !string.IsNullOrWhiteSpace(RootBox.Text))
            InfoText.Text = "Choose options, then click Scan to preview the changes.";
    }

    void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Choose a library folder" };
        if (dlg.ShowDialog(Window.GetWindow(this)) == true) RootBox.Text = dlg.FolderName;
    }

    void Scan_Click(object sender, RoutedEventArgs e) => Scan();

    void Scan()
    {
        if (_busy) return;

        var root = RootBox.Text.Trim();
        if (root.Length == 0)
        {
            InfoText.Text = "Choose a folder to organize first.";
            return;
        }

        try
        {
            _busy = true;
            var options = CurrentOptions();
            _plan = LibraryOrganizer.Build(options);
            PlanGrid.ItemsSource = _plan;

            int todo = _plan.Count(i => i.IsExecutable);
            int unchanged = _plan.Count(i => i.Action == "Unchanged");
            int review = _plan.Count(i => i.Action == "Review");

            SummaryText.Text = $"{todo} to organize, {unchanged} unchanged, {review} to review";
            InfoText.Text = todo == 0
                ? (review > 0 ? "Nothing can be organized automatically. See the rows marked Review."
                              : "Everything is already in the right place.")
                : "Review the list, then click Organize. Nothing has been changed yet.";

            var updated = _settings with
            {
                OrganizeRoot = root,
                OrganizeBuckets = options.LetterBuckets,
                OrganizeRenameFiles = options.RenameFiles,
                OrganizeRenameFolders = options.RenameFolders,
                OrganizeScope = ScopeCombo.SelectedIndex switch { 1 => "movies", 2 => "tv", _ => "both" }
            };
            _settings = updated;
            _saveSettings?.Invoke(updated);
        }
        catch (Exception ex)
        {
            InfoText.Text = "Scan failed: " + ex.Message;
        }
        finally
        {
            _busy = false;
        }
    }

    async void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (_plan.Count == 0) Scan();
        if (_plan.Count == 0) return;

        var todo = _plan.Where(i => i.IsExecutable).ToList();
        if (todo.Count == 0)
        {
            InfoText.Text = "Nothing to change.";
            return;
        }

        if (_settings.DryRun)
        {
            InfoText.Text = $"Dry run: {todo.Count} operation(s) would run. Nothing was changed.";
            return;
        }

        var answer = MessageBox.Show(Window.GetWindow(this),
            $"Organize {todo.Count} item(s) under:\n{RootBox.Text.Trim()}\n\nFiles will be moved and folders renamed.",
            "Organize", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        ApplyButton.IsEnabled = false;
        UndoButton.IsEnabled = false;
        _busy = true;
        try
        {
            InfoText.Text = "Organizing...";
            var result = await Task.Run(() => LibraryOrganizer.Apply(_plan));

            if (result.Batch.Moves.Count > 0 || (result.Batch.RenamedDirs?.Count ?? 0) > 0)
                _applied?.Invoke(result.Batch);

            var folders = result.Batch.RenamedDirs?.Count ?? 0;
            _status?.Invoke($"Organized {result.Batch.Moves.Count} file(s) and {folders} folder(s).");
            RebuildSilently();
            InfoText.Text = result.Errors.Count == 0
                ? $"Done. {result.Batch.Moves.Count} file(s) moved, {folders} folder(s) renamed."
                : $"Done with {result.Errors.Count} problem(s). First: {result.Errors[0]}";
        }
        catch (Exception ex)
        {
            InfoText.Text = "Organize failed: " + ex.Message;
        }
        finally
        {
            _busy = false;
            ApplyButton.IsEnabled = true;
            UndoButton.IsEnabled = true;
        }
    }

    void Undo_Click(object sender, RoutedEventArgs e)
    {
        var answer = MessageBox.Show(Window.GetWindow(this),
            "Undo the last organize or rename batch?", "Undo",
            MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes) return;

        var message = _undo?.Invoke() ?? "Undo is unavailable.";
        _status?.Invoke(message);
        if (!string.IsNullOrWhiteSpace(RootBox.Text)) Scan();
        InfoText.Text = message;
    }

    /// <summary>Recomputes the preview without changing the info line or settings.</summary>
    void RebuildSilently()
    {
        try
        {
            _plan = LibraryOrganizer.Build(CurrentOptions());
            PlanGrid.ItemsSource = _plan;

            int todo = _plan.Count(i => i.IsExecutable);
            int unchanged = _plan.Count(i => i.Action == "Unchanged");
            int review = _plan.Count(i => i.Action == "Review");
            SummaryText.Text = $"{todo} to organize, {unchanged} unchanged, {review} to review";
        }
        catch
        {
            // Keep the previous preview if the rescan fails.
        }
    }

    OrganizeOptions CurrentOptions()
    {
        var scope = ScopeCombo.SelectedIndex;
        return new OrganizeOptions(
            RootBox.Text.Trim(),
            _settings.MovieFolder,
            _settings.TvFolder,
            _settings.MovieTemplate,
            _settings.TvTemplate,
            BucketsCheck.IsChecked == true,
            RenameFilesCheck.IsChecked == true,
            RenameFoldersCheck.IsChecked == true,
            IncludeMovies: scope != 2,
            IncludeTv: scope != 1);
    }
}
