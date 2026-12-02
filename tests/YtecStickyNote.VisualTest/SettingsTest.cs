using System.IO;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Threading;
using YtecStickyNote.Services;
using System.Windows.Controls;
using YtecStickyNote;

internal static class SettingsTest
{
    internal static FrameworkElement Open(MainWindow window)
    {
        ((Button)window.FindName("SettingsButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var dialog = window.OwnedWindows.OfType<Window>().Single(w => w.Title == UiText.Settings && w.IsVisible);
        return (FrameworkElement)dialog.Content;
    }

    internal static async Task VerifyAutoGrow(MainWindow window, RichTextBox editor, string testRoot)
    {
        var original = WindowPlacementService.GetNativeBounds(window);
        var center = new Point(original.Left + original.Width / 2, original.Top + original.Height / 2);
        var display = MonitorLayoutService.GetCurrentMonitorGeometries()
            .Single(m => new Rect(m.X, m.Y, m.Width, m.Height).Contains(center));
        WindowPlacementService.TryApplyBounds(window, new Rect(display.WorkX, display.WorkY, 600, 500));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var initial = WindowPlacementService.GetNativeBounds(window);
        var panel = Open(window);
        var check = (CheckBox)panel.FindName("AutoGrowCheck");
        if (check.IsChecked != false || window.FindName("StorageButton") != null)
            throw new InvalidOperationException("高さの初期値または設定の配置が不正です。");
        Window.GetWindow(panel).Close();
        editor.Document.Blocks.Clear();
        for (var i = 0; i < 100; i++) editor.Document.Blocks.Add(new Paragraph(new Run("試験")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (WindowPlacementService.GetNativeBounds(window) != initial || editor.ExtentHeight <= editor.ViewportHeight)
            throw new InvalidOperationException("固定モードでサイズまたはスクロール範囲が不正です。");
        panel = Open(window);
        check.IsChecked = true;
        check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Window.GetWindow(panel).Close();
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var grown = WindowPlacementService.GetNativeBounds(window);
        if (grown.TopLeft != initial.TopLeft || grown.Width != initial.Width || grown.Height <= initial.Height ||
            grown.Bottom != display.WorkY + display.WorkHeight || editor.ExtentHeight <= editor.ViewportHeight ||
            !File.Exists(Path.Combine(testRoot, "auto-grow.enabled")))
            throw new InvalidOperationException($"下端の自動拡張に失敗しました。{initial} → {grown}, bottom={display.WorkY + display.WorkHeight}");
        editor.Document.Blocks.Clear();
        editor.Document.Blocks.Add(new Paragraph(new Run("短い本文")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        if (WindowPlacementService.GetNativeBounds(window) != grown)
            throw new InvalidOperationException("削除後に付箋が縮みました。");
        WindowPlacementService.TryApplyBounds(window, initial);
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        for (var i = 0; i < 15; i++) editor.Document.Blocks.Add(new Paragraph(new Run("追記")));
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        var typed = WindowPlacementService.GetNativeBounds(window);
        if (typed.Height <= initial.Height || typed.Bottom >= grown.Bottom)
            throw new InvalidOperationException($"入力時に必要な高さだけ伸びません。{initial} → {typed}");
        panel = Open(window);
        check.IsChecked = false;
        check.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Window.GetWindow(panel).Close();
        if (File.Exists(Path.Combine(testRoot, "auto-grow.enabled")))
            throw new InvalidOperationException("固定モードの選択を保持できません。");
        editor.Document.Blocks.Clear();
        WindowPlacementService.TryApplyBounds(window, original);
    }
}
