using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace YtecStickyNote;

public partial class PreferencesPanel : UserControl
{
    private readonly MainWindow _note;

    private readonly string _settingsDirectory;

    internal PreferencesPanel(MainWindow note, string settingsDirectory)
    {
        _note = note;
        _settingsDirectory = settingsDirectory;
        InitializeComponent();
        AutoStartCheck.Checked += note.AutoStartCheck_Changed;
        AutoStartCheck.Unchecked += note.AutoStartCheck_Changed;
        OpenFolderMenu.Click += note.OpenDataFolderButton_Click;
        AutoGrowCheck.Click += note.AutoGrow_Click;
    }

    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        LanguageButton.ContextMenu.PlacementTarget = LanguageButton;
        LanguageButton.ContextMenu.IsOpen = true;
    }

    private void LanguageMenu_Opened(object sender, RoutedEventArgs e)
    {
        foreach (MenuItem item in LanguageButton.ContextMenu.Items)
            item.IsChecked = Equals(item.Tag, UiLanguage.Preference);
    }

    private void SelectLanguage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem { Tag: string choice } || choice == UiLanguage.Preference) return;
        try
        {
            UiLanguage.SavePreference(_settingsDirectory, choice);
            LanguageNotice.Text = UiLanguage.RestartHint;
        }
        catch (Exception ex) when (MainWindow.IsStorageError(ex))
        {
            LanguageNotice.Text = (UiLanguage.IsEnglish ? "Could not save the language setting. " : "表示言語を保存できません。") + ex.Message;
        }
        LanguageNotice.Visibility = Visibility.Visible;
    }

    private void StorageButton_Click(object sender, RoutedEventArgs e)
    {
        _note.UpdateStorageMenu();
        var menu = StorageButton.ContextMenu;
        menu.PlacementTarget = StorageButton;
        menu.Placement = PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private async void ReloadStorage_Click(object sender, RoutedEventArgs e) => await _note.ChangeStorageAsync(MainWindow.StorageAction.Reload);
    private async void CopyStorage_Click(object sender, RoutedEventArgs e) => await _note.ChangeStorageAsync(MainWindow.StorageAction.Copy);
    private async void ExistingStorage_Click(object sender, RoutedEventArgs e) => await _note.ChangeStorageAsync(MainWindow.StorageAction.Existing);
    private async void DefaultStorage_Click(object sender, RoutedEventArgs e) => await _note.ChangeStorageAsync(MainWindow.StorageAction.Default);
    private async void RecoveryStorage_Click(object sender, RoutedEventArgs e) => await _note.ChangeStorageAsync(MainWindow.StorageAction.Recovery);
    private async void HistoryStorage_Click(object sender, RoutedEventArgs e) => await _note.ChangeStorageAsync(MainWindow.StorageAction.History);

}
