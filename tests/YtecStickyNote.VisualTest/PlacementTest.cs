using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YtecStickyNote;
using YtecStickyNote.Models;
using YtecStickyNote.Services;

internal static class PlacementTest
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out Bounds bounds);

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);

    private static Rect Actual(Window window)
    {
        if (!GetWindowRect(new WindowInteropHelper(window).Handle, out var b))
            throw new InvalidOperationException("ウィンドウ座標を取得できません。");
        return new Rect(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top);
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    public static int Run(string? previousRoot = null, Rect? saved = null)
    {
        var root = previousRoot ?? Path.Combine(Path.GetTempPath(), $"keisai-placement-{Guid.NewGuid():N}");
        AppRuntimeOptions.EnableTestModeForCurrentProcess(root);
        var notes = new PortableDataService(root);
        if (previousRoot is null) notes.Save(new AppState { PlainText = "位置試験用の本文" });
        var original = File.ReadAllBytes(notes.StateFilePath);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources["AppFont"] = new FontFamily("Yu Gothic UI");
        var window = new MainWindow();
        var result = 1;
        window.Loaded += async (_, _) =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                async Task Ready(MainWindow w)
                {
                    while (((RichTextBox)w.FindName("Editor")).IsReadOnly) await Task.Delay(20, timeout.Token);
                }
                await Ready(window);
                if (saved is { } restored)
                {
                    await Task.Delay(1600, timeout.Token);
                    if (Actual(window) != restored) throw new InvalidOperationException("別プロセスでの再起動後に位置を復元できません。");
                    result = 0;
                    await window.TryExitApplicationAsync();
                    return;
                }
                if (window.FindName("PlacementButton") is not Button open)
                    throw new InvalidOperationException("付箋にディスプレイ配置操作がありません。");
                var monitors = MonitorLayoutService.GetCurrentMonitorGeometries().OrderBy(m => m.Name).ToArray();
                var target = (ComboBox)window.FindName("PlacementDisplays");
                var grid = (UniformGrid)window.FindName("PlacementPositions");
                var popup = (Popup)window.FindName("PlacementPopup");
                Rect expected = Rect.Empty;
                foreach (var monitor in monitors)
                {
                    for (var index = 0; index < 9; index++)
                    {
                        Click(open);
                        if (!popup.IsOpen || target.Items.Count != monitors.Length || grid.Children.Count != 9)
                            throw new InvalidOperationException("接続画面と9位置を表示できません。");
                        if (index == 0) target.IsDropDownOpen = true;
                        target.SelectedValue = monitor.Name;
                        target.IsDropDownOpen = false;
                        if (!popup.IsOpen) throw new InvalidOperationException("画面を選んだだけで配置操作が閉じました。");
                        if (!Equals(target.SelectedValue, monitor.Name)) throw new InvalidOperationException("対象画面がありません。");
                        Click((Button)grid.Children[index]);
                        await Task.Delay(30, timeout.Token);
                        var actual = Actual(window);
                        var scale = monitor.ScaleMilli / 1000d;
                        var w = Math.Min(Math.Round(520 * scale), monitor.WorkWidth);
                        var h = Math.Min(Math.Round(620 * scale), monitor.WorkHeight);
                        var dx = monitor.WorkWidth - w;
                        var dy = monitor.WorkHeight - h;
                        double[] xs = [0, Math.Floor(dx / 2), dx];
                        double[] ys = [0, Math.Floor(dy / 2), dy];
                        expected = new Rect(monitor.WorkX + xs[index % 3], monitor.WorkY + ys[index / 3], w, h);
                        if (actual != expected || popup.IsOpen)
                            throw new InvalidOperationException($"{monitor.Name} の位置{index + 1}が不一致。期待 {expected}、実測 {actual}");
                    }
                }
                window.HideToTray();
                window.RestoreFromTray();
                await Task.Delay(1800, timeout.Token);
                if (Actual(window) != expected) throw new InvalidOperationException("配置直後のトレイ復帰で位置が変わりました。");
                Click(open);
                if (!Equals(target.SelectedValue, monitors[^1].Name))
                    throw new InvalidOperationException("開き直した時に現在の画面が選択されていません。");
                var panel = (FrameworkElement)popup.Child;
                panel.UpdateLayout();
                var bitmap = new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth), (int)Math.Ceiling(panel.ActualHeight),
                    96, 96, PixelFormats.Pbgra32);
                bitmap.Render(panel);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                Directory.CreateDirectory("artifacts/visual-test");
                using (var image = File.Create("artifacts/visual-test/placement.png")) encoder.Save(image);

                // Send a configuration-change notification only to the isolated test window.
                SendMessage(new WindowInteropHelper(window).Handle, 0x007e, IntPtr.Zero, IntPtr.Zero);
                await Task.Delay(60, timeout.Token);
                Click((Button)grid.Children[0]);
                if (!popup.IsOpen || Actual(window) != expected ||
                    ((TextBlock)window.FindName("PlacementMessage")).Visibility != Visibility.Visible)
                    throw new InvalidOperationException("構成変更中に古い選択から移動しました。");
                popup.IsOpen = false;
                await Task.Delay(2000, timeout.Token);

                window.WindowState = WindowState.Maximized;
                Click(open);
                target.SelectedValue = monitors[^1].Name;
                var profiles = new WindowProfileService(root);
                using (File.Open(profiles.BackupFilePath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    Click((Button)grid.Children[4]);
                    while (!open.ToolTip.ToString()!.Contains("位置を保存できません")) await Task.Delay(20, timeout.Token);
                    if (window.WindowState != WindowState.Normal || Actual(window).Size != expected.Size)
                        throw new InvalidOperationException("最大化から元のサイズで配置できません。");
                }
                Click(open);
                Click((Button)grid.Children[8]);
                while (open.ToolTip.ToString()!.Contains("位置を保存できません")) await Task.Delay(20, timeout.Token);
                if (Actual(window) != expected) throw new InvalidOperationException("書込失敗後の再配置に失敗しました。");
                if (!await window.TryExitApplicationAsync()) throw new InvalidOperationException("終了保存できません。");
                var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
                child.ArgumentList.Add("--placement-restore");
                child.ArgumentList.Add(root);
                child.ArgumentList.Add(expected.ToString(CultureInfo.InvariantCulture));
                using var process = Process.Start(child) ?? throw new InvalidOperationException("再起動できません。");
                await process.WaitForExitAsync(timeout.Token);
                if (process.ExitCode != 0) throw new InvalidOperationException("再起動試験が失敗しました。");
                if (!original.SequenceEqual(File.ReadAllBytes(notes.StateFilePath)))
                    throw new InvalidOperationException("位置変更で付箋の本文ファイルが変わりました。");
                Console.WriteLine($"{monitors.Length}画面×9位置と、トレイ復帰・再起動後の位置・本文を確認しました。");
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { app.Shutdown(result); }
        };
        return app.Run(window);
    }
}
