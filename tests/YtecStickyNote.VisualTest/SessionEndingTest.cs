using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using YtecStickyNote;
using YtecStickyNote.Services;

internal static class SessionEndingTest
{
    public static int Run(bool hidden)
    {
        var root = Path.Combine(Path.GetTempPath(), $"keisai-session-test-{Guid.NewGuid():N}");
        AppRuntimeOptions.EnableTestModeForCurrentProcess(root);
        var app = new App();
        app.InitializeComponent();
        Exception? failure = null;
        var tested = false;
        app.Startup += (_, _) => app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () =>
        {
            try
            {
                var window = (MainWindow)app.MainWindow;
                var editor = (RichTextBox)window.FindName("Editor");
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                while (editor.IsReadOnly) await Task.Delay(10, timeout.Token);
                var canonical = new PortableDataService(root);
                using var heldWriteLock = new FileStream(Path.Combine(canonical.DataDirectory, ".keisai-write.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                var closed = false;
                window.Closed += (_, _) => closed = true;
                editor.AppendText("終了通知直前の未保存メモ");
                if (hidden) window.HideToTray();
                else SettingsTest.Open(window);

                EnumThreadWindows(GetCurrentThreadId(), (handle, _) =>
                {
                    SendMessage(handle, 0x0011, IntPtr.Zero, IntPtr.Zero); // WM_QUERYENDSESSION
                    return true;
                }, IntPtr.Zero);

                if (closed || File.Exists(new PortableDataService(root).StateFilePath))
                {
                    throw new InvalidOperationException("終了可否を問い合わせている間に、ウィンドウを閉じるか保存先へ書き込んでいます。");
                }
                tested = true;
            }
            catch (Exception ex)
            {
                failure = ex;
                app.Shutdown(1);
            }
        }));

        app.Run();
        if (failure is not null || !tested)
        {
            Console.Error.WriteLine(failure?.ToString() ?? "Windows終了通知のテストが実行されませんでした。");
            return 1;
        }
        var locations = new StorageLocationService(Path.Combine(root, "data"), root);
        var recovery = locations.FindLatestRecovery();
        if (recovery is null || locations.ReadExisting(recovery).Loaded.State.GetCurrentPage().PlainText != "終了通知直前の未保存メモ")
        {
            Console.Error.WriteLine("終了直前の本文をPC側で復旧できませんでした。");
            return 1;
        }
        Console.WriteLine("Windows終了通知への応答・終了直前の本文の復旧に成功しました。");
        return 0;
    }

    private delegate bool WindowCallback(IntPtr handle, IntPtr parameter);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint threadId, WindowCallback callback, IntPtr parameter);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);
}
