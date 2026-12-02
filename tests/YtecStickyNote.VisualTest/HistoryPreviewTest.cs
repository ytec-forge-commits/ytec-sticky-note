using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YtecStickyNote;
using YtecStickyNote.Services;

internal static class HistoryPreviewTest
{
    public static int Run(string output)
    {
        var root = Path.Combine(Path.GetTempPath(), $"keisai-history-test-{Guid.NewGuid():N}");
        var source = new PortableDataService(root);
        Directory.CreateDirectory(source.HistoryDirectory);
        var older = Path.Combine(source.HistoryDirectory, "自宅PC.json");
        File.WriteAllText(older, """{"Version":3,"LastSavedAt":"2026-12-01T17:20:30+09:00","Pages":[{"PlainText":"金曜日の準備　印刷は30部"},{"PlainText":"受付用の名札を持参する"}]}""");
        File.WriteAllText(Path.Combine(source.HistoryDirectory, "職場PC.json"),
            """{"Version":3,"LastSavedAt":"2026-12-02T09:15:12+09:00","Pages":[{"PlainText":"金曜日の準備　印刷は40部"},{"PlainText":"来客用の資料を追加する"}]}""");
        File.WriteAllText(Path.Combine(source.HistoryDirectory, "invalid.json"), "{");
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var window = new HistoryPreviewWindow(source);
        Exception? failure = null;
        window.Loaded += async (_, _) =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var grid = (DataGrid)window.FindName("Candidates");
                var status = (TextBlock)window.FindName("Status");
                while (!status.Text.Contains("読み込めなかった")) await Task.Delay(20, timeout.Token);
                if (grid.Items.Count != 2 || ((HistoryPreview)grid.Items[0]).FilePath == older)
                    throw new InvalidOperationException($"保存日時順の一覧が不正です。件数={grid.Items.Count}, 並び順={string.Join(", ", grid.Items.OfType<HistoryPreview>().Select(i => i.DisplayTime))}, sort={grid.Items.SortDescriptions.Count}, status={status.Text}");
                var bytes = Directory.EnumerateFiles(source.HistoryDirectory).Sum(path => new FileInfo(path).Length);
                if (window.FindName("Usage") is not TextBlock usage || !usage.Text.Contains("3件") ||
                    usage.ToolTip?.ToString() != $"{bytes:N0} バイト")
                    throw new InvalidOperationException("破損履歴を含む件数・合計容量が表示されません。");
                grid.Focus();
                grid.SelectedIndex = 1;
                var choose = (Button)window.FindName("Choose");
                while (!choose.IsEnabled) await Task.Delay(20, timeout.Token);
                var pages = (ListBox)window.FindName("PagePreviews");
                if (pages.Items.Count != 2 || !pages.Items[1].ToString()!.Contains("名札"))
                    throw new InvalidOperationException("選んだ候補の本文が表示されません。");
                window.UpdateLayout();
                var layout = (FrameworkElement)window.Content;
                var bitmap = new RenderTargetBitmap((int)layout.ActualWidth, (int)layout.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(layout);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
                using (var stream = File.Create(output)) encoder.Save(stream);
                choose.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            catch (Exception ex)
            {
                failure = ex;
                window.Close();
            }
        };
        var accepted = window.ShowDialog();
        app.Shutdown();
        if (failure is not null) throw failure;
        if (accepted != true || window.Selection?.FilePath != older) throw new InvalidOperationException("別の履歴が選ばれました。");
        var locations = new StorageLocationService(source.DataDirectory, root);
        var restored = locations.CopyHistory(window.Selection, Path.Combine(root, "restored"));
        if (!File.ReadAllBytes(older).SequenceEqual(File.ReadAllBytes(restored.Service.StateFilePath)))
            throw new InvalidOperationException("選択した履歴と復元結果が一致しません。");
        Console.WriteLine("保存日時順の比較、破損候補の除外、全ページのプレビュー、選んだ版の復元を確認しました。");
        return 0;
    }
}
