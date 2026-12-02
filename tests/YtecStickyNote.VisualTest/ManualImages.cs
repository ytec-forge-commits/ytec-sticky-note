using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using YtecStickyNote;
using YtecStickyNote.Models;
using YtecStickyNote.Services;

internal static class ManualImages
{
    public static int Run(string language)
    {
        var english = language == "en";
        var root = Directory.CreateTempSubdirectory("keisai-guide-").FullName;
        AppRuntimeOptions.EnableTestModeForCurrentProcess(root);
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(english ? "en-US" : "ja-JP");
        var output = Directory.CreateDirectory(Path.Combine("docs", "screenshots")).FullName;
        var notes = new PortableDataService(root);
        var state = new AppState { PlainText = english ? "Saturday at the park\nMeet at the south gate at 10." : "土曜日の公園散歩\n10時に南口で待ち合わせ。" };
        notes.Save(state);
        state.Pages.Add(new NotePageState { PlainText = english ? "What to bring\nWater bottle\nPicnic blanket\nLibrary book" : "持ち物リスト\n水筒\nレジャーシート\n返却する本" });
        state.CurrentPageId = state.Pages[1].Id;
        notes.Save(state);
        var app = new App();
        app.InitializeComponent();
        app.Dispatcher.InvokeAsync(async () =>
        {
            var code = 1;
            try
            {
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                var window = (MainWindow)app.MainWindow;
                var editor = (RichTextBox)window.FindName("Editor");
                while (editor.IsReadOnly) await Task.Delay(25, timeout.Token);
                window.Width = 560;
                window.Height = 570;
                ((ToggleButton)window.FindName("ThemeSakura")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                while (((TextBlock)window.FindName("SaveStatusText")).Text != UiText.Saved) await Task.Delay(25, timeout.Token);
                Capture((FrameworkElement)window.Content, "note");
                ((Button)window.FindName("PlacementButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var placement = (Popup)window.FindName("PlacementPopup");
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture((FrameworkElement)placement.Child, "position");
                placement.IsOpen = false;
                var preferences = SettingsTest.Open(window);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
                Capture(preferences, "settings");
                Window.GetWindow(preferences).Close();
                var history = new HistoryPreviewWindow(notes) { Owner = window };
                history.Show();
                while (!((Button)history.FindName("AddFiles")).IsEnabled) await Task.Delay(25, timeout.Token);
                ((DataGrid)history.FindName("Candidates")).SelectedIndex = 0;
                while (history.Selection is null) await Task.Delay(25, timeout.Token);
                ((ListBox)history.FindName("PagePreviews")).SelectedIndex = 1;
                // The guide shows sample notes only. Omit the workstation-specific path from the image.
                ((TextBlock)history.FindName("SourcePath")).Visibility = Visibility.Hidden;
                Capture((FrameworkElement)history.Content, "history");
                history.Close();
                if (!await window.TryExitApplicationAsync()) throw new IOException("Could not close the sample note.");
                code = 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); }
            finally { app.Shutdown(code); }
        }, DispatcherPriority.ApplicationIdle);
        return app.Run();

        void Capture(FrameworkElement view, string name)
        {
            view.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(view.ActualWidth), (int)Math.Ceiling(view.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(view);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file = File.Create(Path.Combine(output, $"{name}-{language}.png"));
            encoder.Save(file);
        }
    }
}
