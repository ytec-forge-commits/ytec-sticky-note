using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows;
using Forms = System.Windows.Forms;
using WpfApplication = System.Windows.Application;

namespace YtecStickyNote;

public partial class App : WpfApplication
{
    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private MainWindow? _mainWindow;
    private Forms.NotifyIcon? _trayIcon;
    private Forms.ContextMenuStrip? _trayMenu;
    private Icon? _trayDrawingIcon;

    protected override async void OnStartup(StartupEventArgs e)
    {
        var profile = Services.AppRuntimeProfile.Detect();
        UiLanguage.Initialize(Services.StorageLocationService.ForProfile(profile).SettingsDirectory);
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            NoteDialog.Show(
                UiText.UnexpectedError(args.Exception.Message),
                UiText.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        if (AppRuntimeOptions.ShouldWaitForStartupData)
        {
            var ready = await WaitForStartupDataAsync();
            if (Dispatcher.HasShutdownStarted)
            {
                return;
            }
            if (!ready)
            {
                Shutdown();
                return;
            }
        }

        var mutexName = AppRuntimeOptions.IsTestMode
            ? $"Local\\YTEC-Sticky-Note-TestMode-{Environment.ProcessId}"
            : "Local\\YTEC-Sticky-Note-SingleInstance";
        _singleInstanceMutex = new Mutex(true, mutexName, out var isFirstInstance);
        _ownsSingleInstanceMutex = isFirstInstance;
        if (!isFirstInstance)
        {
            NoteDialog.Show(
                UiText.AlreadyRunning,
                UiText.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        _mainWindow = new MainWindow();
        MainWindow = _mainWindow;
        if (AppRuntimeOptions.TestDisplay is string display && !_mainWindow.TrySetInitialTestDisplay(display))
        {
            Shutdown(1);
            return;
        }
        _mainWindow.Show();
        try
        {
            InitializeTrayIcon();
        }
        catch (Exception ex)
        {
            _mainWindow.EnableTaskbarFallback();
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            NoteDialog.Show(
                UiText.TrayUnavailable(ex.Message),
                UiText.AppName,
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void InitializeTrayIcon()
    {
        _trayDrawingIcon = LoadTrayIcon();

        var showItem = new Forms.ToolStripMenuItem(UiText.ShowNote);
        showItem.Click += (_, _) => Dispatcher.Invoke(ShowMainWindow);

        var hideItem = new Forms.ToolStripMenuItem(UiText.HideNote);
        hideItem.Click += (_, _) => Dispatcher.Invoke(() => _mainWindow?.HideToTray());

        var exitItem = new Forms.ToolStripMenuItem(UiText.Exit);
        exitItem.Click += async (_, _) => await ExitApplicationAsync();

        _trayMenu = new Forms.ContextMenuStrip { ShowImageMargin = false };
        _trayMenu.Items.Add(showItem);
        _trayMenu.Items.Add(hideItem);
        _trayMenu.Items.Add(new Forms.ToolStripSeparator());
        _trayMenu.Items.Add(exitItem);
        _trayMenu.Opening += (_, _) =>
        {
            var visible = _mainWindow?.IsVisible == true;
            showItem.Enabled = !visible;
            hideItem.Enabled = visible;
        };

        _trayIcon = new Forms.NotifyIcon
        {
            Icon = _trayDrawingIcon,
            Text = UiText.AppName,
            ContextMenuStrip = _trayMenu,
            Visible = true
        };
        _trayIcon.MouseDoubleClick += (_, args) =>
        {
            if (args.Button == Forms.MouseButtons.Left)
            {
                Dispatcher.Invoke(ShowMainWindow);
            }
        };
    }

    private static Icon LoadTrayIcon()
    {
        var resource = WpfApplication.GetResourceStream(new Uri("pack://application:,,,/YTEC-Sticky-Note;component/Assets/app-icon.ico"));
        if (resource is null) return (Icon)SystemIcons.Application.Clone();
        using var stream = resource.Stream;
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }

    private void ShowMainWindow() => _mainWindow?.RestoreFromTray();

    private async Task ExitApplicationAsync()
    {
        if (_mainWindow is not null && !await _mainWindow.TryExitApplicationAsync())
        {
            return;
        }

        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
        }
        Shutdown();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // WPF calls Shutdown after this notification returns. Closing handles local recovery.
        base.OnSessionEnding(e);
        if (!e.Cancel)
        {
            _mainWindow?.PrepareForSessionEnding();
        }
    }

    private static async Task<bool> WaitForStartupDataAsync()
    {
        try
        {
            return await Task.Run(() =>
            {
                var profile = Services.AppRuntimeProfile.Detect();
                var location = Services.StorageLocationService.ForProfile(profile).Resolve();
                return Services.StartupDataAvailability.WaitUntilReadyAsync(
                    AppRuntimeOptions.StartupDataRoot!, AppRuntimeOptions.StartupWaitTimeout,
                    notesDirectory: location.DataDirectory);
            });
        }
        catch (Exception ex) when (YtecStickyNote.MainWindow.IsStorageError(ex))
        {
            // Open the window so the user can repair an invalid location setting.
            return true;
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_trayIcon is not null)
        {
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
        }
        _trayMenu?.Dispose();
        _trayDrawingIcon?.Dispose();

        if (_ownsSingleInstanceMutex)
        {
            _singleInstanceMutex?.ReleaseMutex();
        }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }
}
