using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections;
using YtecStickyNote;
using YtecStickyNote.Models;
using YtecStickyNote.Services;

internal static class EnglishTest
{
    public static int Run(string? existingRoot = null, int step = 0)
    {
        var root = existingRoot ?? Path.Combine(Path.GetTempPath(), $"keisai-language-{Guid.NewGuid():N}");
        AppRuntimeOptions.EnableTestModeForCurrentProcess(root);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(step >= 2 ? "ja-JP" : "en-GB");
        var notes = new PortableDataService(root);
        if (step == 0) notes.Save(new AppState { PlainText = "罫彩の保存先・保存済み" });
        var original = File.ReadAllBytes(notes.StateFilePath);
        var english = step is 0 or 2;
        var app = new App();
        app.InitializeComponent();
        var result = 1;
        app.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                var window = (MainWindow)app.MainWindow;
                var editor = (RichTextBox)window.FindName("Editor");
                while (editor.IsReadOnly) await Task.Delay(20, timeout.Token);
                if (window.Title != (english ? "Keisai" : "罫彩") || !Equals(((Button)SettingsTest.Open(window).FindName("StorageButton")).Content, english ? "Storage ▾" : "保存先 ▾"))
                    throw new InvalidOperationException("英語環境でタイトルと保存先を英語で表示できません。");
                if (new TextRange(editor.Document.ContentStart, editor.Document.ContentEnd).Text.TrimEnd() != "罫彩の保存先・保存済み")
                    throw new InvalidOperationException("表示言語が本文を書き換えました。");
                var place = (Button)window.FindName("PlacementButton");
                place.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                if (!Equals(((Button)((UniformGrid)window.FindName("PlacementPositions")).Children[4]).Content, english ? "Center" : "中央"))
                    throw new InvalidOperationException("配置パネルの位置名が英語になりません。");
                ((Popup)window.FindName("PlacementPopup")).IsOpen = false;
                var history = new HistoryPreviewWindow(notes);
                history.Show();
                while (!((Button)history.FindName("AddFiles")).IsEnabled) await Task.Delay(20, timeout.Token);
                var candidates = (DataGrid)history.FindName("Candidates");
                if (candidates.Items.Count == 0) throw new InvalidOperationException("Missing restore candidates.");
                candidates.SelectedIndex = 0;
                while (history.Selection is null) await Task.Delay(20, timeout.Token);
                var pages = (ListBox)history.FindName("PagePreviews");
                pages.SelectedIndex = 0;
                if (!((Button)history.FindName("AppendPage")).IsEnabled || !pages.Items[0].ToString()!.Contains("罫彩の保存先・保存済み"))
                    throw new InvalidOperationException("The selected page could not be previewed.");
                if (!Equals(((Button)history.FindName("AppendPage")).Content, english ? "Append selected page" : "選んだページを末尾に追加"))
                    throw new InvalidOperationException("復元操作が英語になりません。");
                var tray = typeof(App).GetField("_trayMenu", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(app)!;
                var items = (IEnumerable)tray.GetType().GetProperty("Items")!.GetValue(tray)!;
                if (items.Cast<object>().Last().ToString() != (english ? "Exit" : "終了"))
                    throw new InvalidOperationException("トレイの終了メニューが表示言語と一致しません。");
                if (english && step == 0)
                {
                    var output = Path.GetFullPath("artifacts/visual-test");
                    Directory.CreateDirectory(output);
                    foreach (var width in new[] { 360, 520 })
                    {
                        window.Width = width;
                        window.UpdateLayout();
                        Capture(window, Path.Combine(output, $"english-{width}.png"));
                    }
                    history.UpdateLayout();
                    Capture(history, Path.Combine(output, "english-history.png"));
                }
                history.Close();
                if (step < 3)
                {
                    var button = (Button)SettingsTest.Open(window).FindName("LanguageButton");
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var choice = step switch { 0 => "ja", 1 => "en", _ => "auto" };
                    var item = button.ContextMenu.Items.OfType<MenuItem>().Single(i => Equals(i.Tag, choice));
                    item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    button.ContextMenu.IsOpen = false;
                    if (((TextBlock)SettingsTest.Open(window).FindName("LanguageNotice")).Visibility != Visibility.Visible)
                        throw new InvalidOperationException("言語変更の案内が表示されません。");
                }
                if (!await window.TryExitApplicationAsync() || !original.SequenceEqual(File.ReadAllBytes(notes.StateFilePath)))
                    throw new InvalidOperationException("英語表示で既存の保存内容が変更されました。");
                result = 0;
            }
            catch (Exception ex) { Console.Error.WriteLine(ex); }
            finally { app.Shutdown(result); }
        }, DispatcherPriority.ApplicationIdle);
        var code = app.Run();
        if (code != 0 || step == 3) return code;
        var child = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
        foreach (var arg in new[] { "--language-restart", root, (step + 1).ToString(CultureInfo.InvariantCulture) })
            child.ArgumentList.Add(arg);
        using var process = Process.Start(child)!;
        process.WaitForExit();
        return process.ExitCode;
    }

    private static void Capture(Window window, string file)
    {
        var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(file);
        png.Save(stream);
    }
}
