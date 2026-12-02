using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using Microsoft.Win32;
using YtecStickyNote.Services;
using YtecStickyNote.Models;

namespace YtecStickyNote;

public partial class MainWindow
{
    internal static bool IsStorageError(Exception ex) => ex is IOException or UnauthorizedAccessException or
        InvalidDataException or InvalidOperationException or ArgumentException or NotSupportedException or
        System.Security.SecurityException or System.Text.Json.JsonException;

    internal void UpdateStorageMenu()
    {
        _preferences.StorageButton.ToolTip = _locationError ?? _dataService.DataDirectory;
        _preferences.OpenFolderMenu.IsEnabled = _locationError is null;
        try
        {
            _preferences.RecoveryMenu.IsEnabled = _locations.RecoveryFiles().Any();
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            _preferences.RecoveryMenu.IsEnabled = false;
        }
    }

    internal enum StorageAction { Copy, Existing, Default, Recovery, History, Reload }

    internal async Task ChangeStorageAsync(StorageAction action)
    {
        if (_storageBusy || _allowApplicationExit || _isLoading) return;
        _storageBusy = true;
        if (action is not (StorageAction.History or StorageAction.Recovery)) _saveTimer.Stop();
        try
        {
            HistoryPreview? history = null;
            if (action is StorageAction.History or StorageAction.Recovery)
            {
                var recovery = action == StorageAction.Recovery ? _locations : null;
                var picker = new HistoryPreviewWindow(_dataService, recovery,
                    CanMutatePersistedState && _state.Pages.Count < AppState.MaximumPageCount) { Owner = SettingsOwner };
                if (picker.ShowDialog() != true || picker.Selection is null) return;
                history = picker.Selection;
                if (picker.PageToAppend is int index)
                {
                    await AppendHistoryPageAsync(history, index);
                    return;
                }
            }
            var directory = action switch
            {
                StorageAction.Reload => _locationError is null ? _dataService.DataDirectory : throw new IOException(_locationError),
                StorageAction.Default => _locations.DefaultDirectory,
                _ => PickDirectory(action == StorageAction.Existing ? UiText.ChooseNoteFolder : UiText.ChooseEmptyFolder)
            };
            if (directory is null) return;
            var copy = action == StorageAction.Copy || action == StorageAction.Default &&
                !File.Exists(Path.Combine(directory, "sticky-note.json"));
            if (copy && _savingBlocked) throw new IOException(UiText.CurrentReadFailed);
            var preview = copy || history is not null ? null : await Task.Run(() => _locations.ReadExisting(directory));
            var description = history is not null ? UiText.SwitchToHistory(history.DisplayTime, history.PageCount) :
                preview is null ? UiText.SwitchToCopy :
                UiText.SwitchToFolder(preview.Loaded.State.Pages.Count);
            if (_sessionEnding || NoteDialog.Show(SettingsOwner, UiText.ConfirmLocation(description, directory),
                UiText.StorageTitle, MessageBoxButton.OKCancel, MessageBoxImage.Question,
                MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            IsEnabled = false;
            var source = _dataService;
            if (!await TrySaveAsync(false))
            {
                if (_sessionEnding) return;
                if (NoteDialog.Show(SettingsOwner, UiText.RecoverBeforeSwitch,
                    UiText.AppName, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                CaptureState();
                var snapshot = _state.Snapshot();
                source = await Task.Run(() => _locations.ReadExisting(_locations.SaveRecovery(snapshot)).Service);
            }
            if (_sessionEnding) return;
            var selection = preview ?? await Task.Run(() => history is null
                ? _locations.Copy(source, directory) : _locations.CopyHistory(history, directory));
            foreach (var page in selection.Loaded.State.Pages)
            {
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                if (_sessionEnding) return;
                if (DocumentPersistence.Restore(new FlowDocument(), page.RichTextXamlPackageBase64,
                    page.RichTextRtfBase64) == DocumentRestoreResult.Failed)
                    throw new InvalidDataException(UiText.UnreadablePageFormat);
            }
            await Task.Run(() => _locations.SetLocation(selection));
            if (_sessionEnding) return;
            _isLoading = true;
            _dataService = selection.Service;
            _lastChecked = null;
            _lockedSaveRetrySeconds = 0;
            _pageText.Clear();
            _editedPages.Clear();
            _editorPageId = null;
            _state = selection.Loaded.State;
            _locationError = null;
            _documentRestoreFailed = _savingBlocked = false;
            _revision = _savedRevision = 0;
            Topmost = _state.AlwaysOnTop;
            TopmostButton.IsChecked = Topmost;
            RestoreCurrentPageAfterSwitch();
            _isLoading = false;
            UpdateMutationAvailability();
            UpdateStorageMenu();
            SetSaveStatus(UiText.Saved);
            ShowStatus(UiText.StorageSwitched);
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            if (!_sessionEnding) NoteDialog.Show(SettingsOwner, ex.Message, UiText.RestoreTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _storageBusy = false;
            IsEnabled = true;
            if (!_sessionEnding && _revision != _savedRevision) _saveTimer.Start();
        }
    }

    private async Task AppendHistoryPageAsync(HistoryPreview history, int index)
    {
        IsEnabled = false;
        _saveTimer.Stop();
        await _saveGate.WaitAsync();
        try
        {
            if (_sessionEnding || !CanMutatePersistedState) return;
            var page = await Task.Run(() => history.CopyPage(index));
            if (_sessionEnding) return;
            if (DocumentPersistence.Restore(new FlowDocument(), page.RichTextXamlPackageBase64,
                    page.RichTextRtfBase64) == DocumentRestoreResult.Failed)
                throw new InvalidDataException(UiText.SelectedFormatFailed);

            CaptureState();
            var candidate = _state.Snapshot();
            candidate.Pages.Add(page);
            candidate.CurrentPageId = page.Id;
            candidate.MirrorCurrentPageToLegacyFields();
            // Save uses the active note's last-read hash and validates the page and byte limits.
            await Task.Run(() => _dataService.Save(candidate));
            if (_sessionEnding || _isClosing) return;
            _state = candidate;
            _savedRevision = ++_revision;
            RestoreCurrentPageAfterSwitch();
            SetSaveStatus(UiText.Saved);
            ShowStatus(UiText.PageAppended);
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private string? PickDirectory(string title)
    {
        var picker = new OpenFolderDialog { Title = title };
        return picker.ShowDialog(SettingsOwner) == true ? picker.FolderName : null;
    }
}
