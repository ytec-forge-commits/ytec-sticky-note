using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using YtecStickyNote.Models;
using YtecStickyNote.Services;

namespace YtecStickyNote;

public partial class MainWindow : Window
{
    private const int WmDisplayChange = 0x007E;
    private const int WmEnterSizeMove = 0x0231;
    private const int WmExitSizeMove = 0x0232;
    private const int WmDpiChanged = 0x02E0;
    private const double NoteLineHeight = 30;
    private static readonly Thickness NotePagePadding = new(64, 10, 22, 24);
    private enum BulletState
    {
        Off,
        On,
        Mixed
    }


    private readonly AppRuntimeProfile _runtimeProfile;
    private PortableDataService _dataService;
    private readonly StorageLocationService _locations;
    private string? _locationError;
    private bool _sessionEnding;
    private string _saveStatus = UiText.Preparing;
    private long _revision;
    private long _savedRevision;
    private long _placementRevision;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private bool _storageBusy;
    private readonly DispatcherTimer _externalCheck = new() { Interval = TimeSpan.FromSeconds(5) };
    private (long Size, long Modified)? _lastChecked;
    private bool _checkingExternal;
    private int _lockedSaveRetrySeconds;
    private long _nextLockedSaveRetry;
    private readonly WindowProfileService _windowProfileService;
    private readonly IStartupController _startupController;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _displayStabilizationTimer;
    private readonly WindowLayoutSession _windowLayoutSession = new();
    // WPF owns each editor's native undo stack. Retain only pages with actual edits.
    private readonly Dictionary<string, RichTextBox> _editedPages = new();
    private string? _editorPageId;
    private AppState _state = new();
    private bool _isLoading = true;
    private bool _isClosing;
    private bool _allowApplicationExit;
    private bool _trayAvailable = true;
    private bool _savingBlocked;
    private bool _isUpdatingFormattingControls;
    private bool _isUpdatingAutoStartControl;
    private bool _isSwitchingPage;
    private bool _documentRestoreFailed;
    private bool _isRestoringWindowPlacement;
    private bool _displaySettingsSubscribed;
    private bool _windowPlacementSavingBlocked;
    private bool _isUserMovingOrResizing;
    private HwndSource? _windowSource;
    private WindowState _windowStateBeforeTray = WindowState.Normal;

    private bool CanMutatePersistedState => !_isLoading && !_savingBlocked && !_documentRestoreFailed;

    public MainWindow()
    {
        _runtimeProfile = AppRuntimeProfile.Detect();
        _locations = StorageLocationService.ForProfile(_runtimeProfile);
        try
        {
            _dataService = _locations.Resolve();
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            _locationError = ex.Message;
            _dataService = new PortableDataService(_runtimeProfile.StorageBaseDirectory);
        }
        _windowProfileService = new WindowProfileService(_runtimeProfile.StorageBaseDirectory);
        _startupController = _runtimeProfile.StartupBackend == StartupBackend.PackagedStartupTask
            ? new PackagedStartupController()
            : new PortableStartupController(new StartupService(sourceApplicationDirectory: _runtimeProfile.StorageBaseDirectory));

        InitializeComponent();
        _preferences = new PreferencesPanel(this, _locations.SettingsDirectory);
        _preferences.AutoStartCheck.IsEnabled = !AppRuntimeOptions.IsTestMode;
        _preferences.AutoGrowCheck.IsChecked = File.Exists(AutoGrowPreferencePath);

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _saveTimer.Tick += async (_, _) =>
        {
            _saveTimer.Stop();
            await TrySaveAsync(showErrorDialog: false);
        };

        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.2) };
        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            SaveStatusText.Text = _saveStatus;
        };

        _displayStabilizationTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _displayStabilizationTimer.Tick += DisplayStabilizationTimer_Tick;

    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var loaded = _locationError is null
            ? await Task.Run(_dataService.Load)
            : new LoadResult(new AppState(), true, false, _locationError);
        if (_isClosing || _sessionEnding) return;
        UpdateStorageMenu();
        _state = loaded.State;
        _savingBlocked = !loaded.CanSave;
        SetSaveStatus(loaded.CanSave && loaded.FileExisted ? UiText.Saved : UiText.Unsaved);

        var initialLayoutId = MonitorLayoutService.GetCurrentLayoutId();
        var windowProfile = await ReadWindowProfileAsync(initialLayoutId);
        if (_sessionEnding || _isClosing) return;
        if (_initialTestBounds is { } preview)
        {
            windowProfile = windowProfile with { DesktopBounds = preview };
            _initialTestBounds = null;
        }
        ApplyWindowProfile(windowProfile);
        _windowLayoutSession.Initialize(initialLayoutId, windowProfile.NeedsSave);

        LoadInstalledFonts();
        _state.NormalizePages();
        ApplyTheme(CurrentPage.ThemeId);
        InitializePageEditor(CurrentPage);
        _editorPageId = CurrentPage.Id;

        Topmost = _state.AlwaysOnTop;
        TopmostButton.IsChecked = Topmost;

        UpdatePlaceholder();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
        UpdatePageNavigationControls();
        _isLoading = false;
        UpdateMutationAvailability();
        GrowToFitText();

        if (!loaded.FileExisted || windowProfile.NeedsSave)
        {
            ScheduleSave(notesChanged: !loaded.FileExisted);
        }

        var testMode = AppRuntimeOptions.IsTestMode;
        if (!testMode)
        {
            try
            {
                var startupStatus = await _startupController.GetStatusAsync();
                if (startupStatus == StartupRegistrationStatus.NeedsSecurityUpgrade)
                {
                    var response = NoteDialog.Show(
                        UiText.StartupUpgradeIntro +
                        UiText.StartupUpgradeYes +
                        UiText.StartupUpgradeNo +
                        UiText.StartupUpgradeRequired,
                        UiText.StartupUpgradeTitle,
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning,
                        MessageBoxResult.Yes);
                    await _startupController.SetEnabledAsync(response == MessageBoxResult.Yes);
                    startupStatus = await _startupController.GetStatusAsync();
                    ShowStatus(
                        startupStatus == StartupRegistrationStatus.Enabled
                            ? UiText.StartupUpgraded
                            : UiText.StartupRemoved,
                        sticky: true);
                }

                SetAutoStartCheckState(startupStatus == StartupRegistrationStatus.Enabled);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or
                SecurityException or COMException or System.Text.Json.JsonException)
            {
                SetAutoStartCheckState(false);
                ShowStatus(UiText.StartupUnknown, sticky: true);
            }
        }
        if (_isClosing || _sessionEnding) return;
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += SystemEvents_DisplaySettingsChanged;
        _displaySettingsSubscribed = true;
        _windowSource = PresentationSource.FromVisual(this) as HwndSource;
        _windowSource?.AddHook(WindowMessageHook);
        if (!string.IsNullOrWhiteSpace(loaded.Warning))
        {
            SetSaveStatus(UiText.LoadError);
            Editor.IsReadOnly = true;
            NoteDialog.Show(loaded.Warning, UiText.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else if (_documentRestoreFailed)
        {
            SetSaveStatus(UiText.BodyRestoreFailed);
            Editor.IsReadOnly = true;
            NoteDialog.Show(
                UiText.BodyRestoreWarning,
                UiText.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        else if (!string.IsNullOrWhiteSpace(windowProfile.Warning))
        {
            SetSaveStatus(UiText.PositionError);
            NoteDialog.Show(windowProfile.Warning, UiText.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        else
        {
            if (testMode) ShowStatus(UiText.TestMode, sticky: true);
        }

        if (_preferences.RecoveryMenu.IsEnabled)
        {
            ShowStatus(UiText.RecoveryAvailable, sticky: true);
        }
        _externalCheck.Tick += CheckExternalChange;
        _externalCheck.Start();
        Editor.Focus();
    }

    private async void CheckExternalChange(object? sender, EventArgs e)
    {
        if (_isClosing || _sessionEnding || _allowApplicationExit || _storageBusy || _savingBlocked ||
            _checkingExternal || _saveGate.CurrentCount == 0) return;
        if (_savedRevision != _revision)
        {
            if (_lockedSaveRetrySeconds > 0 && !_saveTimer.IsEnabled && Environment.TickCount64 >= _nextLockedSaveRetry)
                await TrySaveAsync(showErrorDialog: false);
            return;
        }
        _checkingExternal = true;
        var service = _dataService;
        var stamp = _lastChecked;
        var revision = _revision;
        try
        {
            var changed = await Task.Run(() => service.HasExternalChange(ref stamp));
            if (_isClosing || _sessionEnding || _storageBusy || service != _dataService || revision != _revision || _savedRevision != _revision) return;
            _lastChecked = stamp;
            if (changed) SetSaveStatus(UiText.ExternalChange);
            else if (_saveStatus == UiText.StorageUnavailable) SetSaveStatus(UiText.Saved);
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            if (!_isClosing && !_sessionEnding && !_storageBusy && service == _dataService &&
                revision == _revision && _savedRevision == _revision)
            {
                _lastChecked = null;
                SetSaveStatus(UiText.StorageUnavailable);
            }
        }
        finally
        {
            _checkingExternal = false;
        }
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _externalCheck.Stop();
        _displayStabilizationTimer.Stop();
        _windowSource?.RemoveHook(WindowMessageHook);
        _windowSource = null;

        if (_displaySettingsSubscribed)
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= SystemEvents_DisplaySettingsChanged;
            _displaySettingsSubscribed = false;
        }
    }

    private void SystemEvents_DisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished)
        {
            return;
        }

        Dispatcher.BeginInvoke(BeginDisplayTransition);
    }

    private IntPtr WindowMessageHook(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (message)
        {
            case WmEnterSizeMove:
                _isUserMovingOrResizing = true;
                break;
            case WmExitSizeMove:
                if (_isUserMovingOrResizing)
                {
                    _isUserMovingOrResizing = false;
                    Dispatcher.BeginInvoke(MarkUserPlacementChanged);
                }
                break;
            case WmDisplayChange:
                Dispatcher.BeginInvoke(BeginDisplayTransition);
                break;
            case WmDpiChanged when !_isUserMovingOrResizing && !_isRestoringWindowPlacement:
                Dispatcher.BeginInvoke(() =>
                {
                    if (MonitorLayoutService.GetCurrentLayoutId() != _windowLayoutSession.LayoutId)
                        BeginDisplayTransition();
                });
                break;
        }

        return IntPtr.Zero;
    }

    private void BeginDisplayTransition()
    {
        if (_isClosing || _isLoading)
        {
            return;
        }

        _placementRevision++;
        _windowLayoutSession.BeginDisplayTransition();
        _displayStabilizationTimer.Stop();
        _displayStabilizationTimer.Start();
    }

    private void DisplayStabilizationTimer_Tick(object? sender, EventArgs e)
    {
        var stableLayoutId = _windowLayoutSession.ObserveDisplayLayout(MonitorLayoutService.GetCurrentLayoutId());
        if (stableLayoutId is null)
        {
            return;
        }

        _displayStabilizationTimer.Stop();
        ApplyStableWindowLayout(stableLayoutId, scheduleSave: true);
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_isClosing)
        {
            return;
        }

        if (_sessionEnding)
        {
            _isClosing = true;
            if (_revision != _savedRevision && !_isLoading)
            {
                try
                {
                    CaptureState();
                    _locations.SaveRecovery(_state.Snapshot());
                }
                catch (Exception ex) when (IsStorageError(ex))
                {
                    Trace.TraceWarning(UiText.ShutdownSaveFailed);
                }
            }
            return;
        }

        e.Cancel = true;
        if (_trayAvailable)
        {
            HideToTray();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(async () => await TryExitApplicationAsync()));
        }
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized && !_allowApplicationExit && _trayAvailable)
        {
            HideToTray();
        }
        else if (WindowState is WindowState.Normal or WindowState.Maximized)
        {
            _windowStateBeforeTray = WindowState;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;

        if (e.Key == Key.F && modifiers == ModifierKeys.Control)
        {
            OpenSearchPanel();
            e.Handled = true;
            return;
        }

        if (SearchPanel.Visibility == Visibility.Visible && e.Key == Key.Escape)
        {
            CloseSearchPanel();
            e.Handled = true;
            return;
        }

        if (SearchPanel.Visibility == Visibility.Visible && e.Key == Key.F3)
        {
            MoveSearchResult((modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
            e.Handled = true;
            return;
        }

        if (Editor.IsKeyboardFocusWithin &&
            e.Key == Key.V &&
            modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            PastePlainText();
            e.Handled = true;
            return;
        }

        if (CanMutatePersistedState && Editor.IsKeyboardFocusWithin && e.Key == Key.Enter && modifiers == ModifierKeys.Shift)
        {
            EditingCommands.EnterLineBreak.Execute(null, Editor);
            e.Handled = true;
        }
    }

    private static readonly KeyGesture TimestampGesture = new(Key.D, ModifierKeys.Control | ModifierKeys.Shift);
    public static RoutedUICommand InsertTimestampCommand { get; } = new(
        UiText.InsertTimestamp, nameof(InsertTimestampCommand), typeof(MainWindow),
        new InputGestureCollection { TimestampGesture });

    private void InsertTimestamp_CanExecute(object sender, CanExecuteRoutedEventArgs e)
    {
        e.CanExecute = CanMutatePersistedState && Editor.IsEnabled && !Editor.IsReadOnly &&
            (e.OriginalSource == Editor || e.OriginalSource is Visual element && Editor.IsAncestorOf(element));
        e.Handled = true;
    }

    private void InsertTimestamp_Executed(object sender, ExecutedRoutedEventArgs e)
    {
        if (!CanMutatePersistedState || Editor.IsReadOnly) return;
        Editor.Focus();
        using (Editor.DeclareChangeBlock())
        {
            Editor.Selection.Text = DateTime.Now.ToString("yyyy/MM/dd HH:mm", CultureInfo.InvariantCulture);
            Editor.CaretPosition = Editor.Selection.End;
        }
        e.Handled = true;
    }

    private void Editor_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!CanMutatePersistedState || Keyboard.Modifiers != ModifierKeys.None)
        {
            return;
        }

        var handled = e.Key switch
        {
            Key.Enter => RichTextListEditing.TryExitEmptyListItem(Editor),
            Key.Back => RichTextListEditing.TryRemoveListMarkerAtItemStart(Editor),
            _ => false
        };
        if (!handled)
        {
            return;
        }

        e.Handled = true;
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
        ScheduleSave();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            return;
        }

        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_trayAvailable)
        {
            HideToTray();
        }
        else
        {
            WindowState = WindowState.Minimized;
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    public void HideToTray()
    {
        if (WindowState is WindowState.Normal or WindowState.Maximized)
        {
            _windowStateBeforeTray = WindowState;
        }
        _settingsWindow?.Close();
        Hide();
    }

    public void EnableTaskbarFallback()
    {
        _trayAvailable = false;
        ShowInTaskbar = true;
    }

    public void RestoreFromTray()
    {
        RestoreCurrentWindowLayout();
        var restoredState = _windowStateBeforeTray == WindowState.Maximized
            ? WindowState.Maximized
            : WindowState.Normal;
        WindowState = WindowState.Normal;
        Show();
        WindowState = restoredState;
        Activate();
        Editor.Focus();
    }

    internal void PrepareForSessionEnding()
    {
        _sessionEnding = true;
        _saveTimer.Stop();
        _displayStabilizationTimer.Stop();
        _statusTimer.Stop();
    }

    public async Task<bool> TryExitApplicationAsync()
    {
        if (_isClosing) return true;
        if (_storageBusy || _allowApplicationExit) return false;
        _allowApplicationExit = true;
        IsEnabled = false;
        _saveTimer.Stop();
        try
        {
            if (!await TrySaveAsync(showErrorDialog: true)) return false;
            _isClosing = true;
            Close();
            return true;
        }
        finally
        {
            _allowApplicationExit = false;
            if (!_isClosing) IsEnabled = true;
        }
    }

    private void TopmostButton_Changed(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        Topmost = TopmostButton.IsChecked == true;
        _state.AlwaysOnTop = Topmost;
        ScheduleSave();
    }

    private void BoldButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        EditingCommands.ToggleBold.Execute(null, Editor);
        Editor.Focus();
        ScheduleSave();
    }

    private void ItalicButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        EditingCommands.ToggleItalic.Execute(null, Editor);
        Editor.Focus();
        ScheduleSave();
    }

    private void UnderlineButton_Click(object sender, RoutedEventArgs e) => ToggleDecoration(TextDecorationLocation.Underline);

    private void StrikeButton_Click(object sender, RoutedEventArgs e) => ToggleDecoration(TextDecorationLocation.Strikethrough);

    private void CenterAlignButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        var isCentered = IsSelectionValue(Block.TextAlignmentProperty, TextAlignment.Center);
        Editor.Selection.ApplyPropertyValue(Block.TextAlignmentProperty, isCentered ? TextAlignment.Left : TextAlignment.Center);
        Editor.Focus();
        UpdateFormattingButtons();
        ScheduleSave();
    }

    private void BulletButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        var state = GetBulletState();
        var selectionStart = Editor.Selection.Start;
        var selectionEnd = Editor.Selection.End;

        Editor.BeginChange();
        try
        {
            if (state == BulletState.On)
            {
                RemoveBulletsFromSelectedParagraphs();
            }
            else
            {
                ApplyDiscBulletsToUnbulletedParagraphs();
            }

            Editor.Selection.Select(selectionStart, selectionEnd);
            ConfigureSelectedBulletLists();
        }
        finally
        {
            Editor.EndChange();
        }

        Editor.Focus();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
        ScheduleSave();
    }

    private void ApplyDiscBulletsToUnbulletedParagraphs()
    {
        var selectedParagraphs = GetSelectedParagraphs();
        if (selectedParagraphs.Count > 0 && selectedParagraphs.All(paragraph => GetContainingList(paragraph) is null))
        {
            Editor.Selection.Select(selectedParagraphs[0].ContentStart, selectedParagraphs[^1].ContentEnd);
            EditingCommands.ToggleBullets.Execute(null, Editor);
            return;
        }

        var paragraphs = selectedParagraphs
            .Where(paragraph => !IsParagraphBulleted(paragraph))
            .ToList();

        foreach (var paragraph in paragraphs)
        {
            if (IsParagraphBulleted(paragraph))
            {
                continue;
            }

            Editor.Selection.Select(paragraph.ContentStart, paragraph.ContentEnd);
            EditingCommands.ToggleBullets.Execute(null, Editor);
        }
    }

    private void RemoveBulletsFromSelectedParagraphs()
    {
        var paragraphs = GetSelectedParagraphs()
            .Where(IsParagraphBulleted)
            .OrderByDescending(GetListDepth)
            .ToList();

        foreach (var paragraph in paragraphs)
        {
            if (!IsParagraphBulleted(paragraph))
            {
                continue;
            }

            Editor.Selection.Select(paragraph.ContentStart, paragraph.ContentEnd);
            EditingCommands.ToggleBullets.Execute(null, Editor);
        }
    }

    private void ConfigureSelectedBulletLists()
    {
        foreach (var list in GetSelectedParagraphs()
                     .Select(GetContainingList)
                     .Where(list => list is not null)
                     .Cast<List>()
                     .Distinct())
        {
            if (!IsUnorderedList(list))
            {
                continue;
            }

            list.MarkerStyle = TextMarkerStyle.Disc;
            ApplyListIndent(list);
        }
    }

    private void ToggleDecoration(TextDecorationLocation location)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        var propertyValue = Editor.Selection.GetPropertyValue(Inline.TextDecorationsProperty);
        var current = propertyValue as TextDecorationCollection;
        var decorations = new TextDecorationCollection();

        if (current is not null)
        {
            foreach (var decoration in current.Where(item => item.Location != location))
            {
                decorations.Add(decoration.CloneCurrentValue());
            }
        }

        var hasDecoration = current?.Any(item => item.Location == location) == true;
        if (!hasDecoration)
        {
            var source = location == TextDecorationLocation.Underline ? TextDecorations.Underline : TextDecorations.Strikethrough;
            decorations.Add(source[0].CloneCurrentValue());
        }

        Editor.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, decorations);
        Editor.Focus();
        UpdateFormattingButtons();
        ScheduleSave();
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        if (Editor.CanUndo)
        {
            Editor.Undo();
        }

        Editor.Focus();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
    }

    private void RedoButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        if (Editor.CanRedo)
        {
            Editor.Redo();
        }

        Editor.Focus();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
    }

    private void ClearFormattingButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState || Editor.Selection.IsEmpty)
        {
            Editor.Focus();
            return;
        }

        Editor.BeginChange();
        try
        {
            Editor.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, Editor.FontFamily);
            Editor.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, Editor.FontSize);
            Editor.Selection.ApplyPropertyValue(TextElement.FontWeightProperty, Editor.FontWeight);
            Editor.Selection.ApplyPropertyValue(TextElement.FontStyleProperty, Editor.FontStyle);
            Editor.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, Editor.Foreground);
            Editor.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, new TextDecorationCollection());
        }
        finally
        {
            Editor.EndChange();
        }

        Editor.Focus();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
        ScheduleSave();
    }

    private void PastePlainTextMenuItem_Click(object sender, RoutedEventArgs e) => PastePlainText();

    private void PastePlainText()
    {
        if (Editor.IsReadOnly || !Clipboard.ContainsText(TextDataFormat.UnicodeText))
        {
            return;
        }

        var text = Clipboard.GetText(TextDataFormat.UnicodeText);
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        Editor.BeginChange();
        try
        {
            Editor.Selection.Text = text;
        }
        finally
        {
            Editor.EndChange();
        }

        Editor.Focus();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
        ScheduleSave();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e) => OpenSearchPanel();

    private void CloseSearchButton_Click(object sender, RoutedEventArgs e) => CloseSearchPanel();

    private void SearchPreviousButton_Click(object sender, RoutedEventArgs e)
    {
        MoveSearchResult(-1);
        SearchBox.Focus();
    }

    private void SearchNextButton_Click(object sender, RoutedEventArgs e)
    {
        MoveSearchResult(1);
        SearchBox.Focus();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (IsLoaded && SearchPanel.Visibility == Visibility.Visible)
        {
            RefreshSearchResults(selectFirst: true);
        }
    }

    private void SearchBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.F3))
        {
            return;
        }

        MoveSearchResult((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift ? -1 : 1);
        e.Handled = true;
    }

    private void OpenSearchPanel()
    {
        SearchPanel.Visibility = Visibility.Visible;
        RefreshSearchResults(selectFirst: true);
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void CloseSearchPanel()
    {
        SearchPanel.Visibility = Visibility.Collapsed;
        _searchGeneration++;
        Editor.Focus();
    }

    private void FontFamilyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || !CanMutatePersistedState || _isUpdatingFormattingControls || FontFamilyCombo.SelectedItem is not FontChoice font)
        {
            return;
        }

        Editor.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily(font.FamilyName));
        Editor.Focus();
        UpdateFormattingButtons();
        ScheduleSave();
    }

    private void FontSizeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || !CanMutatePersistedState || _isUpdatingFormattingControls || FontSizeCombo.SelectedItem is not ComboBoxItem item ||
            !double.TryParse(item.Tag as string, out var size))
        {
            return;
        }

        Editor.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, size);
        Editor.Focus();
        UpdateFormattingButtons();
        ScheduleSave();
    }

    private void FontColorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded || !CanMutatePersistedState || _isUpdatingFormattingControls ||
            FontColorCombo.SelectedItem is not ComboBoxItem item || item.Tag is not string colorText)
        {
            return;
        }

        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(colorText)!;
        Editor.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, brush);
        Editor.Focus();
        UpdateFormattingButtons();
        ScheduleSave();
    }

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState || _isSwitchingPage || sender is not ToggleButton button || button.Tag is not string themeId)
        {
            return;
        }

        ApplyTheme(themeId);
        CurrentPage.ThemeId = NoteTheme.Find(themeId).Id;
        ScheduleSave();
    }

    private void ApplyTheme(string? themeId)
    {
        var theme = NoteTheme.Find(themeId);

        Paper.PaperColor = theme.Paper;
        Paper.RuleColor = theme.Rule;
        Paper.MarginColor = theme.Margin;
        ShellBorder.Background = new SolidColorBrush(theme.Paper);
        ShellBorder.BorderBrush = new SolidColorBrush(Color.FromArgb(95, theme.Accent.R, theme.Accent.G, theme.Accent.B));
        TitleBar.Background = new SolidColorBrush(theme.Chrome);
        var bandColor = Blend(theme.Paper, theme.Chrome, 0.48);
        FormattingBar.Background = new SolidColorBrush(bandColor);
        SettingsBar.Background = new SolidColorBrush(bandColor);

        foreach (var themeButton in GetThemeButtons())
        {
            themeButton.IsChecked = string.Equals(themeButton.Tag as string, theme.Id, StringComparison.OrdinalIgnoreCase);
        }
    }

    private IEnumerable<ToggleButton> GetThemeButtons()
    {
        yield return ThemeLemon;
        yield return ThemeSakura;
        yield return ThemeMint;
        yield return ThemeSky;
        yield return ThemeIvory;
        yield return ThemeLavender;
        yield return ThemePeach;
        yield return ThemeAqua;
        yield return ThemeGray;
        yield return ThemeMocha;
    }

    private NotePageState CurrentPage => _state.GetCurrentPage();

    private void PreviousPageButton_Click(object sender, RoutedEventArgs e) => MoveToAdjacentPage(-1);

    private void NextPageButton_Click(object sender, RoutedEventArgs e) => MoveToAdjacentPage(1);

    private void AddPageButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState || _state.Pages.Count >= AppState.MaximumPageCount)
        {
            return;
        }

        CaptureCurrentPage();
        var insertionIndex = _state.GetCurrentPageIndex() + 1;
        var addedPage = new NotePageState
        {
            ThemeId = CurrentPage.ThemeId
        };
        _state.Pages.Insert(insertionIndex, addedPage);
        _state.CurrentPageId = addedPage.Id;
        RestoreCurrentPageAfterSwitch();
        ScheduleSave();
    }

    private void DeletePageButton_Click(object sender, RoutedEventArgs e)
    {
        if (!CanMutatePersistedState || _state.Pages.Count <= 1)
        {
            return;
        }

        var confirmed = AppRuntimeOptions.IsTestMode ||
            NoteDialog.Show(
                UiText.ConfirmDeletePage,
                UiText.DeletePageTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No) == MessageBoxResult.Yes;
        if (!confirmed)
        {
            return;
        }

        CaptureCurrentPage();
        var removedIndex = _state.GetCurrentPageIndex();
        _pageText.Remove(CurrentPage.Id);
        _editorPageId = null;
        _state.Pages.RemoveAt(removedIndex);
        var nextIndex = Math.Min(removedIndex, _state.Pages.Count - 1);
        _state.CurrentPageId = _state.Pages[nextIndex].Id;
        RestoreCurrentPageAfterSwitch();
        ScheduleSave();
    }

    private void MoveToAdjacentPage(int offset, bool fromSearch = false)
    {
        if (!CanMutatePersistedState)
        {
            return;
        }

        var destinationIndex = _state.GetCurrentPageIndex() + offset;
        if (destinationIndex < 0 || destinationIndex >= _state.Pages.Count)
        {
            return;
        }

        CaptureCurrentPage();
        _state.CurrentPageId = _state.Pages[destinationIndex].Id;
        RestoreCurrentPageAfterSwitch(fromSearch);
        ScheduleSave();
    }

    private void RestoreCurrentPageAfterSwitch(bool fromSearch = false)
    {
        _isSwitchingPage = true;
        try
        {
            ApplyTheme(CurrentPage.ThemeId);
            if (_editorPageId is not null && (Editor.CanUndo || Editor.CanRedo))
                _editedPages[_editorPageId] = Editor;
            var cached = _editedPages.Remove(CurrentPage.Id, out var nextEditor);
            nextEditor ??= new RichTextBox
            {
                Name = nameof(Editor),
                Style = Editor.Style,
                Document = new FlowDocument(new Paragraph()) { ColumnWidth = 1000 }
            };
            var menu = Editor.ContextMenu;
            Editor.ContextMenu = null;
            EditorHost.Child = null;
            UnregisterName(nameof(Editor));
            Editor = nextEditor;
            RegisterName(nameof(Editor), Editor);
            Editor.ContextMenu = menu;
            EditorHost.Child = Editor;
            Editor.ApplyTemplate();
            _editorPageId = CurrentPage.Id;
            if (!cached) InitializePageEditor(CurrentPage);
            Paper.ScrollOffset = Editor.VerticalOffset;
        }
        finally
        {
            _isSwitchingPage = false;
        }

        UpdatePlaceholder();
        UpdateFormattingButtons();
        UpdateUndoRedoControls();
        UpdatePageNavigationControls();
        UpdateMutationAvailability();
        if (!fromSearch && SearchPanel.Visibility == Visibility.Visible)
            RefreshSearchResults(selectFirst: true, allowPageJump: false);

        if (_documentRestoreFailed)
        {
            SetSaveStatus(UiText.BodyRestoreFailed);
        }

        if (!fromSearch) Editor.Focus();
    }

    private void UpdatePageNavigationControls()
    {
        _state.NormalizePages();
        var currentIndex = _state.GetCurrentPageIndex();
        var pageCount = _state.Pages.Count;
        var canNavigate = CanMutatePersistedState;
        var canModifyPages = CanMutatePersistedState;

        PreviousPageButton.IsEnabled = canNavigate && currentIndex > 0;
        NextPageButton.IsEnabled = canNavigate && currentIndex < pageCount - 1;
        AddPageButton.IsEnabled = canModifyPages && pageCount < AppState.MaximumPageCount;
        DeletePageButton.IsEnabled = canModifyPages && pageCount > 1;
        PageIndicatorText.Text = $"{currentIndex + 1} / {pageCount}";
    }

    private void UpdateMutationAvailability()
    {
        var canMutate = CanMutatePersistedState;
        Editor.IsReadOnly = !canMutate;
        InsertTimestampButton.CommandTarget = Editor;
        foreach (var control in new Control[]
                 {
                     BoldButton, ItalicButton, UnderlineButton, StrikeButton, CenterAlignButton, BulletButton,
                     ClearFormattingButton, FontFamilyCombo, FontSizeCombo, FontColorCombo, TopmostButton
                 })
        {
            control.IsEnabled = canMutate;
        }

        foreach (var themeButton in GetThemeButtons())
        {
            themeButton.IsEnabled = canMutate;
        }

        PastePlainTextMenuItem.IsEnabled = canMutate;
        UpdateUndoRedoControls();
        UpdatePageNavigationControls();
    }

    internal async void AutoStartCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _isUpdatingAutoStartControl || AppRuntimeOptions.IsTestMode)
        {
            return;
        }

        var enabled = _preferences.AutoStartCheck.IsChecked == true;
        if (enabled)
        {
            var confirmationText = _runtimeProfile.StartupBackend == StartupBackend.PackagedStartupTask
                ? UiText.EnableStartup +
                  UiText.StoreStartupInfo +
                  UiText.ConfirmRegistration
                : UiText.EnableStartup +
                  UiText.PortableStartupInfo +
                  UiText.StartupWaitInfo +
                  UiText.ConfirmRegistration;
            var confirmed = NoteDialog.Show(
                SettingsOwner, confirmationText,
                UiText.StartupTitle,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (confirmed != MessageBoxResult.Yes)
            {
                SetAutoStartCheckState(false);
                return;
            }
        }

        try
        {
            _preferences.AutoStartCheck.IsEnabled = false;
            await _startupController.SetEnabledAsync(enabled);
            SetAutoStartCheckState(await _startupController.IsEnabledAsync());
            ShowStatus(enabled ? UiText.StartupEnabled : UiText.StartupDisabled);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or
            SecurityException or COMException or System.Text.Json.JsonException)
        {
            SetAutoStartCheckState(!enabled);
            NoteDialog.Show(
                UiText.StartupFailed(ex.Message),
                UiText.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        finally
        {
            _preferences.AutoStartCheck.IsEnabled = true;
        }
    }

    private void SetAutoStartCheckState(bool enabled)
    {
        _isUpdatingAutoStartControl = true;
        try
        {
            _preferences.AutoStartCheck.IsChecked = enabled;
        }
        finally
        {
            _isUpdatingAutoStartControl = false;
        }
    }

    internal void OpenDataFolderButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!Directory.Exists(_dataService.DataDirectory)) throw new DirectoryNotFoundException(UiText.StorageMissing);
            Process.Start(new ProcessStartInfo(_dataService.DataDirectory) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or Win32Exception)
        {
            NoteDialog.Show(UiText.OpenFolderFailed(ex.Message), UiText.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdatePlaceholder();
        if (!_isLoading && !_isSwitchingPage)
        {
            UpdateFormattingButtons();
            UpdateUndoRedoControls();
            if (_editorPageId is { } id) _pageText.Remove(id);
            if (SearchPanel.Visibility == Visibility.Visible)
            {
                RefreshSearchResults(selectFirst: false);
            }

            ScheduleSave();
        }
    }

    private void Editor_SelectionChanged(object sender, RoutedEventArgs e)
    {
        if (!_isLoading && !_isSwitchingPage)
        {
            UpdateFormattingButtons();
            UpdateUndoRedoControls();
        }
    }

    private void Editor_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is ScrollViewer)
        {
            Paper.ScrollOffset = e.VerticalOffset;
            if (ReferenceEquals(sender, Editor) && (e.ExtentHeightChange != 0 || e.ViewportHeightChange != 0))
                GrowToFitText();
        }
    }

    private void UpdatePlaceholder()
    {
        if (Editor?.Document is null || PlaceholderText is null)
        {
            return;
        }

        var text = new TextRange(Editor.Document.ContentStart, Editor.Document.ContentEnd).Text;
        PlaceholderText.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateFormattingButtons()
    {
        _isUpdatingFormattingControls = true;
        try
        {
            BoldButton.IsChecked = IsSelectionValue(TextElement.FontWeightProperty, FontWeights.Bold);
            ItalicButton.IsChecked = IsSelectionValue(TextElement.FontStyleProperty, FontStyles.Italic);

            var propertyValue = Editor.Selection.GetPropertyValue(Inline.TextDecorationsProperty);
            var decorations = propertyValue as TextDecorationCollection;
            UnderlineButton.IsChecked = decorations?.Any(item => item.Location == TextDecorationLocation.Underline) == true;
            StrikeButton.IsChecked = decorations?.Any(item => item.Location == TextDecorationLocation.Strikethrough) == true;
            CenterAlignButton.IsChecked = IsSelectionValue(Block.TextAlignmentProperty, TextAlignment.Center);
            BulletButton.IsChecked = GetBulletState() switch
            {
                BulletState.On => true,
                BulletState.Mixed => null,
                _ => false
            };

            UpdateFontFamilySelection();
            UpdateTaggedComboSelection(FontSizeCombo, GetSelectionFontSize());
            UpdateTaggedComboSelection(FontColorCombo, GetSelectionColor());
        }
        finally
        {
            _isUpdatingFormattingControls = false;
        }
    }

    private void UpdateUndoRedoControls()
    {
        var canMutate = CanMutatePersistedState;
        UndoButton.IsEnabled = canMutate && Editor.CanUndo;
        RedoButton.IsEnabled = canMutate && Editor.CanRedo;
        UndoMenuItem.IsEnabled = canMutate && Editor.CanUndo;
        RedoMenuItem.IsEnabled = canMutate && Editor.CanRedo;
    }

    private void UpdateFontFamilySelection()
    {
        var value = Editor.Selection.GetPropertyValue(TextElement.FontFamilyProperty);
        var familyName = value is FontFamily family ? family.Source : null;
        var match = (FontFamilyCombo.ItemsSource as IEnumerable<FontChoice>)?.FirstOrDefault(font =>
            string.Equals(font.FamilyName, familyName, StringComparison.OrdinalIgnoreCase));
        FontFamilyCombo.SelectedItem = match;
        if (match is null)
        {
            FontFamilyCombo.Text = string.Empty;
        }
    }

    private string? GetSelectionFontSize()
    {
        var value = Editor.Selection.GetPropertyValue(TextElement.FontSizeProperty);
        return value is double size ? size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) : null;
    }

    private string? GetSelectionColor()
    {
        var value = Editor.Selection.GetPropertyValue(TextElement.ForegroundProperty);
        return value is SolidColorBrush brush
            ? $"#{brush.Color.R:X2}{brush.Color.G:X2}{brush.Color.B:X2}"
            : null;
    }

    private static void UpdateTaggedComboSelection(ComboBox comboBox, string? tag)
    {
        comboBox.SelectedItem = comboBox.Items.OfType<ComboBoxItem>().FirstOrDefault(item =>
            item.Tag is string itemTag && string.Equals(itemTag, tag, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsSelectionValue(DependencyProperty property, object expected)
    {
        var value = Editor.Selection.GetPropertyValue(property);
        return value != DependencyProperty.UnsetValue && Equals(value, expected);
    }

    private BulletState GetBulletState()
    {
        var hasBulletedParagraph = false;
        var hasOtherParagraph = false;
        TextMarkerStyle? markerStyle = null;
        int? listDepth = null;

        foreach (var paragraph in GetSelectedParagraphs())
        {
            var list = GetContainingList(paragraph);
            if (list is not null && IsUnorderedList(list))
            {
                hasBulletedParagraph = true;
                var paragraphDepth = GetListDepth(paragraph);
                if (markerStyle is null)
                {
                    markerStyle = list.MarkerStyle;
                    listDepth = paragraphDepth;
                }
                else if (markerStyle != list.MarkerStyle || listDepth != paragraphDepth)
                {
                    return BulletState.Mixed;
                }
            }
            else
            {
                hasOtherParagraph = true;
            }

            if (hasBulletedParagraph && hasOtherParagraph)
            {
                return BulletState.Mixed;
            }
        }

        return hasBulletedParagraph ? BulletState.On : BulletState.Off;
    }

    private List<Paragraph> GetSelectedParagraphs()
    {
        var selection = Editor.Selection;
        var paragraphs = new List<Paragraph>();
        foreach (var paragraph in EnumerateParagraphs(Editor.Document.Blocks))
        {
            var isSelected = selection.IsEmpty
                ? paragraph == selection.Start.Paragraph
                : paragraph.ContentStart.CompareTo(selection.End) < 0 &&
                  paragraph.ContentEnd.CompareTo(selection.Start) > 0;
            if (isSelected)
            {
                paragraphs.Add(paragraph);
            }
        }

        AddParagraphIfMissing(paragraphs, selection.Start.Paragraph);
        AddParagraphIfMissing(paragraphs, selection.End.Paragraph);
        return paragraphs;
    }

    private static void AddParagraphIfMissing(ICollection<Paragraph> paragraphs, Paragraph? paragraph)
    {
        if (paragraph is not null && !paragraphs.Contains(paragraph))
        {
            paragraphs.Add(paragraph);
        }
    }

    private static IEnumerable<Paragraph> EnumerateParagraphs(BlockCollection blocks)
    {
        foreach (Block block in blocks)
        {
            switch (block)
            {
                case Paragraph paragraph:
                    yield return paragraph;
                    break;
                case Section section:
                    foreach (var paragraph in EnumerateParagraphs(section.Blocks))
                    {
                        yield return paragraph;
                    }
                    break;
                case List list:
                    foreach (ListItem item in list.ListItems)
                    {
                        foreach (var paragraph in EnumerateParagraphs(item.Blocks))
                        {
                            yield return paragraph;
                        }
                    }
                    break;
            }
        }
    }

    private static bool IsParagraphBulleted(Paragraph paragraph) =>
        GetContainingList(paragraph) is { } list && IsUnorderedList(list);

    private static List? GetContainingList(Paragraph paragraph)
    {
        TextElement? element = paragraph;
        while (element?.Parent is TextElement parent)
        {
            if (parent is List list)
            {
                return list;
            }

            element = parent;
        }

        return null;
    }

    private static int GetListDepth(Paragraph paragraph)
    {
        var depth = 0;
        TextElement? element = paragraph;
        while (element?.Parent is TextElement parent)
        {
            if (parent is List)
            {
                depth++;
            }

            element = parent;
        }

        return depth;
    }

    private static bool IsUnorderedList(List list) =>
        list.MarkerStyle >= TextMarkerStyle.Disc && list.MarkerStyle <= TextMarkerStyle.Box;

    private void ApplyDocumentLineLayout()
    {
        // WPF assigns a full line of automatic space between newly created paragraphs.
        Editor.Document.Resources[typeof(Paragraph)] = new Style(typeof(Paragraph))
        {
            Setters = { new Setter(Block.MarginProperty, new Thickness(0)) }
        };
        Editor.Document.PagePadding = NotePagePadding;
        Editor.Document.LineHeight = NoteLineHeight;
        Editor.Document.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        ApplyBlockLineLayout(Editor.Document.Blocks);
    }

    private static void ApplyListIndent(List list)
    {
        list.Margin = new Thickness(0);
        list.Padding = new Thickness(list.FontSize, 0, 0, 0);
        list.MarkerOffset = 2;
    }

    private static void ApplyBlockLineLayout(BlockCollection blocks)
    {
        foreach (Block block in blocks)
        {
            block.LineHeight = NoteLineHeight;
            block.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            block.Margin = new Thickness(0);
            block.Padding = new Thickness(0);

            switch (block)
            {
                case Paragraph paragraph:
                    paragraph.TextIndent = 0;
                    break;
                case Section section:
                    ApplyBlockLineLayout(section.Blocks);
                    break;
                case List list:
                    ApplyListIndent(list);
                    foreach (ListItem item in list.ListItems)
                    {
                        ApplyBlockLineLayout(item.Blocks);
                    }
                    break;
            }
        }
    }

    private void LoadInstalledFonts()
    {
        var fonts = FontCatalog.GetInstalledFonts();
        FontFamilyCombo.ItemsSource = fonts;
        FontFamilyCombo.SelectedItem = fonts.FirstOrDefault(font =>
            string.Equals(font.FamilyName, "Yu Gothic UI", StringComparison.OrdinalIgnoreCase)) ??
            fonts.FirstOrDefault(font => string.Equals(font.FamilyName, "Meiryo", StringComparison.OrdinalIgnoreCase)) ??
            fonts.FirstOrDefault();
    }

    private void InitializePageEditor(NotePageState page)
    {
        Editor.InputBindings.Add(new KeyBinding(InsertTimestampCommand, TimestampGesture));
        Editor.IsUndoEnabled = false;
        var result = DocumentPersistence.Restore(
            Editor.Document,
            page.RichTextXamlPackageBase64,
            page.RichTextRtfBase64);
        if (result == DocumentRestoreResult.Empty && !string.IsNullOrEmpty(page.PlainText))
        {
            Editor.Document.Blocks.Clear();
            Editor.Document.Blocks.Add(new Paragraph(new Run(page.PlainText)));
        }
        ApplyDocumentLineLayout();
        Editor.IsUndoEnabled = true;
        if (result == DocumentRestoreResult.Failed)
        {
            _documentRestoreFailed = true;
            _savingBlocked = true;
        }
    }

    private void ScheduleSave(bool notesChanged = true)
    {
        if (_isLoading || _isClosing || _savingBlocked)
        {
            return;
        }

        if (notesChanged)
        {
            _revision++;
            SetSaveStatus(UiText.Saving);
        }
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private async Task<bool> TrySaveAsync(bool showErrorDialog)
    {
        if (_savingBlocked)
        {
            return true;
        }

        await _saveGate.WaitAsync();
        var writingNote = false;
        try
        {
            if (_sessionEnding || _isClosing) return false;
            var currentLayoutId = MonitorLayoutService.GetCurrentLayoutId();
            if (!_windowLayoutSession.IsDisplayTransition &&
                !string.Equals(currentLayoutId, _windowLayoutSession.LayoutId, StringComparison.Ordinal))
            {
                BeginDisplayTransition();
            }

            var revision = _revision;
            if (_savedRevision != revision)
            {
                CaptureState();
                var snapshot = _state.Snapshot();
                var service = _dataService;
                writingNote = true;
                await Task.Run(() => service.Save(snapshot));
                writingNote = false;
                _lockedSaveRetrySeconds = 0;
                _savedRevision = revision;
                _state.Version = snapshot.Version;
                _state.LastSavedAt = snapshot.LastSavedAt;
                if (_savedRevision == _revision) SetSaveStatus(UiText.Saved);
            }
            if (_sessionEnding || _isClosing) return false;
            await SavePendingPlacementAsync();
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException or
            ArgumentException or NotSupportedException or System.Text.Json.JsonException)
        {
            // Win32 sharing and byte-range locks can clear without another edit. A content conflict requires review.
            var locked = writingNote && ex is IOException { HResult: unchecked((int)0x80070020) or unchecked((int)0x80070021) };
            _lockedSaveRetrySeconds = locked ? Math.Clamp(_lockedSaveRetrySeconds * 2, 5, 60) : 0;
            if (locked) _nextLockedSaveRetry = Environment.TickCount64 + _lockedSaveRetrySeconds * 1000L;
            if (_savedRevision != _revision)
                SetSaveStatus(locked ? UiText.UnsavedLocked : UiText.UnsavedCheckStorage, ex.Message);
            else
                ShowStatus(UiText.PositionSaveError, sticky: true);
            if (showErrorDialog && !_sessionEnding)
            {
                NoteDialog.Show(
                    UiText.ExitSaveFailed(_dataService.DataDirectory, ex.Message),
                    UiText.AppName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            return false;
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private void CaptureState()
    {
        CaptureCurrentPage();
        _state.MirrorCurrentPageToLegacyFields();
        _state.AlwaysOnTop = Topmost;
    }

    private void CaptureCurrentPage()
    {
        var document = DocumentPersistence.Capture(Editor.Document);
        var page = CurrentPage;
        page.RichTextXamlPackageBase64 = document.XamlPackageBase64;
        page.RichTextRtfBase64 = document.RtfBase64;
        page.PlainText = document.PlainText;
    }

    // Caller holds _saveGate. Capture coordinates and layout together, after any asynchronous note write.
    private async Task SavePendingPlacementAsync()
    {
        if (_windowPlacementSavingBlocked || !_windowLayoutSession.PlacementDirty) return;
        var layout = MonitorLayoutService.GetCurrentLayoutId();
        if (!_windowLayoutSession.CanSavePlacement(layout)) return;
        var generation = _placementRevision;
        var placement = CaptureWindowPlacement();
        var pixels = WindowState == WindowState.Normal ? WindowPlacementService.GetNativeBounds(this) : Rect.Empty;
        var desktop = pixels.IsEmpty ? null : new DesktopBounds((int)pixels.X, (int)pixels.Y, (int)pixels.Width, (int)pixels.Height);
        await Task.Run(() => _windowProfileService.Save(layout, placement, desktop));
        if (_placementRevision == generation && _windowLayoutSession.LayoutId == layout)
        {
            _windowLayoutSession.MarkPlacementSaved();
            _placementWarning = null;
            PlacementButton.ToolTip = UiText.PositionHint;
            if (SaveStatusText.Text == UiText.PositionSaveError) SaveStatusText.Text = _saveStatus;
        }
    }

    private WindowStateData CaptureWindowPlacement()
    {
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        return new WindowStateData
        {
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height
        };
    }

    private async Task<WindowProfileLoadResult> ReadWindowProfileAsync(string layoutId)
    {
        var legacy = _state.Window;
        await _saveGate.WaitAsync();
        try
        {
            return await Task.Run(() => _windowProfileService.LoadOrMigrate(layoutId, legacy));
        }
        finally
        {
            _saveGate.Release();
        }
    }

    private void ApplyWindowProfile(WindowProfileLoadResult result)
    {
        _windowPlacementSavingBlocked = !result.CanSave;
        var savedPlacement = result.Placement ?? new WindowStateData();
        var bounds = WindowPlacementService.GetRestoredBounds(savedPlacement);
        var previousState = WindowState;

        _isRestoringWindowPlacement = true;
        try
        {
            if (previousState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }

            var desktop = result.DesktopBounds;
            if (desktop is not { Width: > 0, Height: > 0 } ||
                !WindowPlacementService.TryRestoreDesktopBounds(this, desktop))
            {
                Left = bounds.Left;
                Top = bounds.Top;
                Width = bounds.Width;
                Height = bounds.Height;
            }
            WindowPlacementService.EnsureVisible(this);

            if (previousState == WindowState.Maximized)
            {
                WindowState = WindowState.Maximized;
            }
        }
        finally
        {
            _isRestoringWindowPlacement = false;
        }

    }

    private async void ApplyStableWindowLayout(string layoutId, bool scheduleSave)
    {
        if (_isClosing)
        {
            return;
        }

        var generation = ++_placementRevision;
        var result = await ReadWindowProfileAsync(layoutId);
        if (generation != _placementRevision || _sessionEnding || _isClosing) return;
        ApplyWindowProfile(result);
        _windowLayoutSession.ApplyStableLayout(layoutId, result.NeedsSave);
        if (!string.IsNullOrWhiteSpace(result.Warning))
        {
            SetSaveStatus(UiText.PositionError);
        }
        else if (scheduleSave && result.NeedsSave)
        {
            ScheduleSave(notesChanged: false);
        }
    }

    private void RestoreCurrentWindowLayout()
    {
        var current = MonitorLayoutService.GetCurrentLayoutId();
        if (_windowLayoutSession.IsDisplayTransition ||
            (_windowLayoutSession.PlacementDirty && current == _windowLayoutSession.LayoutId)) return;
        ApplyStableWindowLayout(current, scheduleSave: true);
    }

    private void MarkUserPlacementChanged()
    {
        if (_isLoading || _isClosing || _isRestoringWindowPlacement || WindowState != WindowState.Normal)
        {
            return;
        }

        _windowLayoutSession.MarkUserPlacementChanged();
        if (_windowLayoutSession.PlacementDirty)
        {
            _placementRevision++;
            ScheduleSave(notesChanged: false);
        }
    }

    private void SetSaveStatus(string message, string? detail = null)
    {
        _saveStatus = message;
        _statusTimer.Stop();
        SaveStatusText.Text = message;
        SaveStatusText.ToolTip = detail;
    }

    private void ShowStatus(string message, bool sticky = false)
    {
        if (_savingBlocked || _revision != _savedRevision || SaveStatusText.ToolTip is not null) return;
        SaveStatusText.Text = message;
        _statusTimer.Stop();
        if (!sticky)
        {
            _statusTimer.Start();
        }
    }

    private static Color Blend(Color paper, Color chrome, double chromeWeight)
    {
        var paperWeight = 1 - chromeWeight;
        return Color.FromRgb(
            (byte)Math.Round((paper.R * paperWeight) + (chrome.R * chromeWeight)),
            (byte)Math.Round((paper.G * paperWeight) + (chrome.G * chromeWeight)),
            (byte)Math.Round((paper.B * paperWeight) + (chrome.B * chromeWeight)));
    }
}
