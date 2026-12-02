using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using YtecStickyNote;
using YtecStickyNote.Models;
using YtecStickyNote.Services;

internal static class StorageSwitchTest
{
    [STAThread]
    public static int Run(bool english = false)
    {
        var root = Path.Combine(Path.GetTempPath(), $"keisai-storage-ui-{Guid.NewGuid():N}");
        AppRuntimeOptions.EnableTestModeForCurrentProcess(root);
        var locations = StorageLocationService.ForProfile(AppRuntimeProfile.Detect());
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo(english ? "en-US" : "ja-JP");
        UiLanguage.Initialize(locations.SettingsDirectory);
        var original = locations.Resolve();
        original.Save(new AppState { PlainText = "標準フォルダーの付箋" });
        var selection = locations.Copy(original, Path.Combine(root, "external"));
        locations.SetLocation(selection);
        var external = selection.Service;
        var samePageId = original.Load().State.GetCurrentPage().Id;
        external.Save(new AppState { Pages = [new() { Id = samePageId, PlainText = "移行先の付箋" }] });
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources["AppFont"] = new FontFamily("Yu Gothic UI");
        var window = new MainWindow();
        var result = 1;
        window.Loaded += async (_, _) =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                RichTextBox CurrentEditor() => (RichTextBox)window.FindName("Editor");
                string Body() => new TextRange(CurrentEditor().Document.ContentStart, CurrentEditor().Document.ContentEnd).Text.TrimEnd();
                while (CurrentEditor().IsReadOnly) await Task.Delay(20, timeout.Token);
                if (Body() != "移行先の付箋") throw new InvalidOperationException("選択した保存先を表示できません。");

                var status = (TextBlock)window.FindName("SaveStatusText");
                CurrentEditor().AppendText("（移行先だけの入力）");
                while (status.Text != (english ? "Saved" : "保存済み")) await Task.Delay(30, timeout.Token);
                external.Load();
                external.Save(new AppState { Pages = [new() { Id = samePageId, PlainText = "別PCで更新した本文" }] });
                var preserved = File.ReadAllBytes(external.StateFilePath);
                while (!status.Text.StartsWith(english ? "Note changed on disk" : "保存先が変化"))
                {
                    if (timeout.IsCancellationRequested) throw new InvalidOperationException($"Expected a storage change notification. Actual: {status.Text}");
                    await Task.Delay(40);
                }
                var privateInstance = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(MainWindow).GetMethod("ScheduleSave", privateInstance)!.Invoke(window, [false]);
                await (Task<bool>)typeof(MainWindow).GetMethod("TrySaveAsync", privateInstance)!.Invoke(window, [false])!;
                if (!status.Text.StartsWith(english ? "Note changed on disk" : "保存先が変化"))
                    throw new InvalidOperationException($"位置保存で本文の競合表示が消えました。{status.Text}");

                var button = (Button)SettingsTest.Open(window).FindName("StorageButton");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var menu = button.ContextMenu;
                var item = menu.Items.OfType<MenuItem>().Single(i => i.Header.ToString()!.StartsWith(english ? "Return to default folder" : "標準の保存先"));
                menu.IsOpen = false;
                var thread = GetCurrentThreadId();
                var accept = Task.Run(async () =>
                {
                    var accepted = false;
                    while (!accepted)
                    {
                        EnumThreadWindows(thread, (handle, _) =>
                        {
                            var title = new StringBuilder(128);
                            GetWindowText(handle, title, title.Capacity);
                            if (title.ToString() != (english ? "Keisai storage" : "罫彩の保存先")) return true;
                            accepted = PostMessage(handle, 0x0111, 1, IntPtr.Zero); // WM_COMMAND / IDOK
                            return false;
                        }, IntPtr.Zero);
                        await Task.Delay(20, timeout.Token);
                    }
                });
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                await accept;
                while (Body() != "標準フォルダーの付箋" || !window.IsEnabled)
                    await Task.Delay(20, timeout.Token);
                if (CurrentEditor().CanUndo || CurrentEditor().CanRedo)
                    throw new InvalidOperationException("同じページIDの別の保存先に編集履歴が混入しました。");
                // Cover both the note itself and the cooperating writer's lock.
                var lockedFile = english ? Path.Combine(original.DataDirectory, ".keisai-write.lock") : original.StateFilePath;
                var pin = (ToggleButton)window.FindName("TopmostButton");
                var mint = (ToggleButton)window.FindName("ThemeMint");
                var pinned = pin.IsChecked != true;
                using (File.Open(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    if (!english && locations.Resolve().Load().CanSave)
                        throw new InvalidOperationException("起動時に読めない正本を上書き可能として扱いました。");
                    CurrentEditor().AppendText("に追記");
                    mint.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    pin.IsChecked = pinned;
                    if (Body() != "標準フォルダーの付箋に追記" || mint.IsChecked != true || window.Topmost != pinned)
                        throw new InvalidOperationException("ロック中の本文・背景・最前面の変更が反映されません。");
                    while (!status.Text.StartsWith(english ? "Unsaved" : "未保存")) await Task.Delay(30, timeout.Token);
                    // Exercise the transient notification used by startup settings without changing Windows settings.
                    typeof(MainWindow).GetMethod("ShowStatus", privateInstance)!
                        .Invoke(window, ["自動起動を登録しました", false]);
                    await Task.Delay(2600, timeout.Token);
                    if (!status.Text.StartsWith(english ? "Unsaved" : "未保存")) throw new InvalidOperationException($"保存失敗後の表示が不正です。{status.Text}");
                }
                using var retryTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                while (!Equals(status.Text, english ? "Saved" : "保存済み"))
                {
                    if (retryTimeout.IsCancellationRequested)
                        throw new InvalidOperationException("ロック解除後、追加の操作なしで保存が完了しません。");
                    await Task.Delay(50);
                }
                var saved = original.Load().State;
                if (saved.GetCurrentPage().PlainText != "標準フォルダーの付箋に追記" || saved.GetCurrentPage().ThemeId != "mint" || saved.AlwaysOnTop != pinned)
                    throw new InvalidOperationException("ロック中の編集内容が保存されません。");
                if (english)
                {
                    // Simulate Drive replacing the primary while Keisai is waiting for a writer.
                    using (File.Open(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        CurrentEditor().AppendText(" (local)");
                        using var busyTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
                        while (!Equals(status.Text, UiText.UnsavedLocked)) await Task.Delay(30, busyTimeout.Token);
                        var other = new PortableDataService(Path.Combine(root, "other-pc"));
                        other.Save(new AppState { PlainText = "External revision" });
                        File.Move(other.StateFilePath, original.StateFilePath, overwrite: true);
                    }
                    var externalBytes = File.ReadAllBytes(original.StateFilePath);
                    using var conflictTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                    while (!Equals(status.Text, UiText.UnsavedCheckStorage)) await Task.Delay(30, conflictTimeout.Token);
                    if (!Equals(status.ToolTip, UiText.NoteConflict) || !externalBytes.SequenceEqual(File.ReadAllBytes(original.StateFilePath))
                        || !Body().EndsWith(" (local)", StringComparison.Ordinal))
                        throw new InvalidOperationException("ロック中に到着した他PCの版、または未保存の編集が失われました。");
                    Console.WriteLine("ロック解除後の自動保存と、他PC更新時の上書き防止を確認しました。");
                    result = 0;
                    return;
                }
                if (!await window.TryExitApplicationAsync()) throw new InvalidOperationException("終了時の保存に失敗しました。");
                var reloaded = locations.Resolve();
                if (reloaded.DataDirectory != locations.DefaultDirectory ||
                    reloaded.Load().State.GetCurrentPage().PlainText != "標準フォルダーの付箋に追記" ||
                    !preserved.SequenceEqual(File.ReadAllBytes(external.StateFilePath)))
                    throw new InvalidOperationException("切替後の本文または移行元の保護を確認できません。");
                Console.WriteLine("保存先メニュー・標準先の確認・切替後の編集と再読込が成功しました。");
                result = 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
            }
            finally
            {
                app.Shutdown(result);
            }
        };
        return app.Run(window);
    }

    private delegate bool WindowCallback(IntPtr handle, IntPtr parameter);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint id, WindowCallback callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder text, int length);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr h, uint msg, nuint wParam, IntPtr lParam);
}
