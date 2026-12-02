using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using YtecStickyNote.Services;

namespace YtecStickyNote;

public partial class MainWindow
{
    private readonly PreferencesPanel _preferences;
    private Window? _settingsWindow;
    private Window SettingsOwner => _settingsWindow ?? this;
    private string AutoGrowPreferencePath => Path.Combine(_locations.SettingsDirectory, "auto-grow.enabled");

    private void OpenSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var dialog = new Window
        {
            Owner = this,
            Title = UiText.Settings,
            Content = _preferences,
            Width = 340,
            Background = new SolidColorBrush(Color.FromRgb(255, 253, 248)),
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        dialog.Closed += (_, _) =>
        {
            dialog.Content = null;
            _settingsWindow = null;
        };
        dialog.PreviewKeyDown += (_, key) =>
        {
            if (key.Key == Key.Escape && !key.Handled)
            {
                key.Handled = true;
                dialog.Close();
            }
        };
        _settingsWindow = dialog;
        dialog.Show();
        _preferences.LanguageButton.Focus();
    }

    internal void AutoGrow_Click(object sender, RoutedEventArgs e)
    {
        var enabled = _preferences.AutoGrowCheck.IsChecked == true;
        try
        {
            if (enabled)
            {
                Directory.CreateDirectory(_locations.SettingsDirectory);
                using var marker = File.Open(AutoGrowPreferencePath, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
            }
            else File.Delete(AutoGrowPreferencePath);
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            _preferences.AutoGrowCheck.IsChecked = !enabled;
            NoteDialog.Show(SettingsOwner, UiText.AutoGrowFailed + "\n" + ex.Message, UiText.Settings,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        GrowToFitText();
    }

    private void GrowToFitText()
    {
        if (_preferences?.AutoGrowCheck.IsChecked != true || _isLoading || _isClosing || _sessionEnding ||
            !IsVisible || WindowState != WindowState.Normal || Editor.ViewportHeight <= 0) return;

        var overflow = Editor.ExtentHeight - Editor.ViewportHeight;
        if (overflow < 0.5) return;
        var bounds = WindowPlacementService.GetNativeBounds(this);
        if (bounds.IsEmpty) return;
        var work = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleY;
        var pixels = Math.Min(Math.Ceiling(overflow * scale), work.Bottom - bounds.Bottom);
        if (pixels >= 1) Height = (bounds.Height + pixels) / scale;
    }
}
