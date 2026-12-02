using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using YtecStickyNote;
using YtecStickyNote.Models;
using YtecStickyNote.Services;

internal static class AppendHistoryTest
{
    public static int Run()
    {
        var root = Path.Combine(Path.GetTempPath(), $"keisai-append-{Guid.NewGuid():N}");
        AppRuntimeOptions.EnableTestModeForCurrentProcess(root);
        var locations = StorageLocationService.ForProfile(AppRuntimeProfile.Detect());
        var active = locations.Resolve();
        active.Save(new AppState { PlainText = "元のページ" });
        var originalId = active.Load().State.GetCurrentPage().Id;
        var rtf = Convert.ToBase64String(Encoding.ASCII.GetBytes(@"{\rtf1\ansi\b bring tags}"));
        var older = locations.SaveRecovery(new AppState
        {
            Pages = [new() { PlainText = "追加しないページ" }, new() { Id = originalId, PlainText = "bring tags",
                ThemeId = "mint", RichTextRtfBase64 = rtf }]
        });
        var oldFile = Path.Combine(older, "sticky-note.json");
        var before = File.ReadAllBytes(oldFile);
        locations.SaveRecovery(new AppState { PlainText = "新しい復旧コピー" });

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources["AppFont"] = new FontFamily("Yu Gothic UI");
        var window = new MainWindow();
        var result = 1;
        window.Loaded += async (_, _) =>
        {
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                RichTextBox CurrentEditor() => (RichTextBox)window.FindName("Editor");
                while (CurrentEditor().IsReadOnly) await Task.Delay(20, timeout.Token);
                CurrentEditor().AppendText("の書きかけ");
                var button = (Button)SettingsTest.Open(window).FindName("StorageButton");
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var item = button.ContextMenu.Items.OfType<MenuItem>().Single(i => i.Name == "RecoveryMenu");
                button.ContextMenu.IsOpen = false;
                var choose = window.Dispatcher.InvokeAsync(async () =>
                {
                    var picker = app.Windows.OfType<HistoryPreviewWindow>().Single();
                    try
                    {
                        var grid = (DataGrid)picker.FindName("Candidates");
                        while (grid.Items.Count != 2) await Task.Delay(20, timeout.Token);
                        grid.SelectedItem = grid.Items.Cast<HistoryPreview>().Single(i => i.FilePath == oldFile);
                        var pages = (ListBox)picker.FindName("PagePreviews");
                        while (pages.Items.Count != 2) await Task.Delay(20, timeout.Token);
                        pages.SelectedIndex = 1;
                        var add = (Button)picker.FindName("AppendPage");
                        if (!add.IsEnabled) throw new InvalidOperationException("選んだページを追加できません。");
                        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    }
                    finally
                    {
                        if (picker.IsVisible) picker.Close();
                    }
                });
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                await (await choose);
                while (!window.IsEnabled || !new TextRange(CurrentEditor().Document.ContentStart, CurrentEditor().Document.ContentEnd).Text.Contains("bring tags"))
                    await Task.Delay(20, timeout.Token);
                var restored = locations.Resolve();
                var state = restored.Load().State;
                if (restored.DataDirectory != active.DataDirectory || state.Pages.Count != 2 ||
                    state.Pages[0].Id != originalId || state.Pages[0].PlainText != "元のページの書きかけ" ||
                    state.Pages[1].Id == originalId || state.Pages[1].Id != state.CurrentPageId ||
                    state.Pages[1].RichTextRtfBase64 != rtf || state.Pages[1].ThemeId != "mint" ||
                    !File.ReadAllBytes(oldFile).SequenceEqual(before))
                    throw new InvalidOperationException("既存ページ・書式・背景・保存先・コピー元の保護に失敗しました。");
                if (!await window.TryExitApplicationAsync()) throw new InvalidOperationException("終了できません。");
                Console.WriteLine("過去の復旧コピーから指定した1ページの追加、書きかけの保持、保存先・復旧元の保護を確認しました。");
                result = 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
            }
            finally { app.Shutdown(result); }
        };
        return app.Run(window);
    }
}
