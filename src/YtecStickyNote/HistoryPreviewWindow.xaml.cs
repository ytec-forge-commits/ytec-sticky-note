using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using YtecStickyNote.Services;

namespace YtecStickyNote;

public partial class HistoryPreviewWindow : Window
{
    private readonly PortableDataService _source;
    private readonly ObservableCollection<HistoryPreview> _candidates = [];
    private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _closing = new();
    private readonly SemaphoreSlim _detailGate = new(1);
    private readonly StorageLocationService? _recovery;
    private readonly bool _canAppend;
    private int _storedFiles;
    private long _storedBytes;
    private bool _sizeUnknown;
    private int _unreadable;
    private string? _scanError;

    public HistoryPreviewWindow(PortableDataService source, StorageLocationService? recovery = null, bool canAppend = true)
    {
        InitializeComponent();
        _source = source;
        _recovery = recovery;
        _canAppend = canAppend;
        if (recovery is not null)
        {
            Title = UiText.RecoveryCopies;
            Heading.Text = UiText.SelectRecovery;
            AddFiles.Visibility = Visibility.Collapsed;
        }
        Candidates.ItemsSource = _candidates;
        var view = CollectionViewSource.GetDefaultView(_candidates);
        view.SortDescriptions.Add(new SortDescription(nameof(HistoryPreview.SavedAt), ListSortDirection.Descending));
        view.SortDescriptions.Add(new SortDescription(nameof(HistoryPreview.FilePath), ListSortDirection.Ascending));
    }

    public HistoryPreview? Selection { get; private set; }

    public int? PageToAppend { get; private set; }

    private string CountStoredFile(string path)
    {
        _storedFiles++;
        try { _storedBytes += new FileInfo(path).Length; }
        catch (Exception ex) when (MainWindow.IsStorageError(ex)) { _sizeUnknown = true; }
        return path;
    }

    private IEnumerable<string> FindLocalFiles()
    {
        if (_recovery is not null)
        {
            foreach (var path in _recovery.RecoveryFiles()) yield return CountStoredFile(path);
            yield break;
        }
        if (Directory.Exists(_source.HistoryDirectory))
            foreach (var path in Directory.EnumerateFiles(_source.HistoryDirectory, "*.json")) yield return CountStoredFile(path);
        if (Directory.Exists(_source.DataDirectory))
            foreach (var path in Directory.EnumerateFiles(_source.DataDirectory, "sticky-note*"))
                if (Path.GetExtension(path).Equals(".bak", StringComparison.OrdinalIgnoreCase) ||
                    Path.GetExtension(path).Equals(".json", StringComparison.OrdinalIgnoreCase))
                    yield return path;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e) => await LoadFilesAsync(FindLocalFiles());

    private async void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Title = UiText.AddOtherFiles, Multiselect = true,
            Filter = UiText.HistoryFilter };
        if (picker.ShowDialog(this) == true) await LoadFilesAsync(picker.FileNames);
    }

    private async Task LoadFilesAsync(IEnumerable<string> paths)
    {
        AddFiles.IsEnabled = false;
        Status.Text = UiText.LoadingHistory;
        var token = _closing.Token;
        try
        {
            await Task.Run(async () =>
            {
                var batch = new List<HistoryPreview>(16);
                foreach (var path in paths)
                {
                    token.ThrowIfCancellationRequested();
                    if (_paths.Contains(path)) continue;
                    try
                    {
                        batch.Add(HistoryPreview.Read(path));
                        _paths.Add(path);
                    }
                    catch (Exception ex) when (MainWindow.IsStorageError(ex))
                    {
                        _unreadable++;
                    }
                    if (batch.Count == 16)
                    {
                        await AppendAsync(batch, token);
                        batch.Clear();
                    }
                }
                await AppendAsync(batch, token);
            }, token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) when (MainWindow.IsStorageError(ex))
        {
            _scanError = ex.Message;
        }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                var label = _recovery is null ? UiText.HistoryFolder : UiText.RecoveryFolder;
                var size = _storedBytes >= 1048576 ? $"{_storedBytes / 1048576d:N1} MiB" :
                    _storedBytes >= 1024 ? $"{_storedBytes / 1024d:N1} KiB" : $"{_storedBytes:N0} B";
                Usage.Text = UiText.FileUsage(label, _storedFiles, size) + (_sizeUnknown || _scanError is not null ? UiText.PartialTotal : "");
                Usage.ToolTip = UiText.ByteCount(_storedBytes);
                Status.Text = _recovery is not null && _candidates.Count == 0 ? UiText.NoRecovery : _candidates.Count == 0 ? UiText.NoCandidates : UiText.CandidateCount(_candidates.Count);
                if (_unreadable > 0) Status.Text += UiText.UnreadableCount(_unreadable);
                if (_scanError is not null) Status.Text += $"　{_scanError}";
                AddFiles.IsEnabled = true;
            }
        }
    }

    private async Task AppendAsync(List<HistoryPreview> batch, CancellationToken token)
    {
        if (batch.Count == 0) return;
        await Dispatcher.InvokeAsync(() =>
        {
            if (token.IsCancellationRequested) return;
            foreach (var item in batch) _candidates.Add(item);
        });
    }

    private async void Candidates_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = Candidates.SelectedItem as HistoryPreview;
        AppendPage.IsEnabled = false;
        Choose.IsEnabled = false;
        Selection = null;
        PagePreviews.ItemsSource = null;
        SourcePath.Text = selected?.FilePath ?? "";
        if (selected is null) return;
        await _detailGate.WaitAsync();
        try
        {
            if (_closing.IsCancellationRequested || Candidates.SelectedItem != selected) return;
            var pages = await Task.Run(selected.PreviewPages);
            if (_closing.IsCancellationRequested || Candidates.SelectedItem != selected) return;
            PagePreviews.ItemsSource = pages;
            Selection = selected;
            Choose.IsEnabled = true;
        }
        catch (Exception ex) when (MainWindow.IsStorageError(ex))
        {
            if (!_closing.IsCancellationRequested && Candidates.SelectedItem == selected)
                SourcePath.Text = ex.Message;
        }
        finally
        {
            _detailGate.Release();
        }
    }

    private void PagePreviews_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        AppendPage.IsEnabled = _canAppend && Selection is not null && PagePreviews.SelectedIndex >= 0;

    private void AppendPage_Click(object sender, RoutedEventArgs e)
    {
        if (!AppendPage.IsEnabled || Selection is null) return;
        PageToAppend = PagePreviews.SelectedIndex;
        DialogResult = true;
    }

    private void Choose_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not null) DialogResult = true;
    }

    private void Window_Closed(object? sender, EventArgs e) => _closing.Cancel();
}
