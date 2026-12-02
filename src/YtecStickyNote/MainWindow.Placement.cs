using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using YtecStickyNote.Services;

namespace YtecStickyNote;

public partial class MainWindow
{
    private Models.DesktopBounds? _initialTestBounds;

    internal bool TrySetInitialTestDisplay(string name)
    {
        var monitor = MonitorLayoutService.GetCurrentMonitorGeometries()
            .FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase));
        if (monitor is null || WindowPlacementService.GetAnchorBounds(monitor, new Size(Width, Height),
                new Size(MinWidth, MinHeight), 4) is not Rect bounds) return false;

        // Position the hidden HWND before Show so a test never flashes on the user's main display.
        new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
        if (!WindowPlacementService.TryApplyBounds(this, bounds)) return false;
        _initialTestBounds = new Models.DesktopBounds((int)bounds.X, (int)bounds.Y, (int)bounds.Width, (int)bounds.Height);
        ShowActivated = false;
        return true;
    }

    private sealed record DisplayChoice(string Name, string Label);
    private string? _placementMenuLayout;
    private string? _placementWarning;
    private static readonly string[] AnchorNames = [UiText.TopLeft, UiText.TopCenter, UiText.TopRight, UiText.MiddleLeft, UiText.Center, UiText.MiddleRight, UiText.BottomLeft, UiText.BottomCenter, UiText.BottomRight];

    private void OpenPlacement_Click(object sender, RoutedEventArgs e)
    {
        var monitors = MonitorLayoutService.GetCurrentMonitorGeometries();
        _placementMenuLayout = MonitorLayoutService.CreateLayoutId(monitors);
        var actual = WindowPlacementService.GetNativeBounds(this);
        var current = monitors.MaxBy(m =>
        {
            var overlap = Rect.Intersect(actual, new Rect(m.X, m.Y, m.Width, m.Height));
            return overlap.IsEmpty ? 0 : overlap.Width * overlap.Height;
        });
        var choices = monitors.OrderBy(m => DisplayNumber(m.Name)).ThenBy(m => m.X)
            .Select((m, i) => new DisplayChoice(m.Name,
                UiText.DisplayLabel(DisplayNumber(m.Name) ?? i + 1, m.Width, m.Height) +
                (m.X == 0 && m.Y == 0 ? UiText.PrimaryDisplay : "") + (m == current ? UiText.CurrentDisplay : ""))).ToList();
        PlacementDisplays.ItemsSource = choices;
        PlacementDisplays.SelectedValue = current?.Name;
        if (PlacementPositions.Children.Count == 0)
        {
            foreach (var name in AnchorNames)
            {
                var button = new Button { Content = name, Margin = new Thickness(2), Padding = new Thickness(4) };
                button.Click += ApplyPlacement_Click;
                PlacementPositions.Children.Add(button);
            }
        }
        PlacementMessage.Visibility = Visibility.Collapsed;
        if (_placementWarning is not null) PlacementError(_placementWarning);
        PlacementPopup.IsOpen = true;
        PlacementDisplays.Focus();
    }

    private static int? DisplayNumber(string name)
    {
        const string prefix = @"\\.\DISPLAY";
        return name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && int.TryParse(name.AsSpan(prefix.Length), out var n) ? n : null;
    }

    private void PlacementPopup_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || PlacementDisplays.IsDropDownOpen) return;
        PlacementPopup.IsOpen = false;
        PlacementButton.Focus();
        e.Handled = true;
    }

    private void PlacementError(string message)
    {
        PlacementMessage.Text = message;
        PlacementMessage.Visibility = Visibility.Visible;
    }

    private void ReportPlacementWarning(string detail)
    {
        _placementWarning = UiText.PositionSaveErrorDetail(detail);
        PlacementButton.ToolTip = _placementWarning;
        ShowStatus(UiText.PositionSaveError, sticky: true);
    }

    private async void ApplyPlacement_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _sessionEnding || _isClosing || PlacementDisplays.SelectedValue is not string device) return;
        var monitors = MonitorLayoutService.GetCurrentMonitorGeometries();
        var layout = MonitorLayoutService.CreateLayoutId(monitors);
        var target = monitors.FirstOrDefault(m => m.Name == device);
        if (_windowLayoutSession.IsDisplayTransition || layout != _placementMenuLayout ||
            layout != _windowLayoutSession.LayoutId || target is null || device == "virtual-desktop")
        {
            PlacementError(UiText.DisplayChanged);
            return;
        }
        var maximized = WindowState == WindowState.Maximized;
        var size = maximized ? RestoreBounds.Size : new Size(ActualWidth, ActualHeight);
        var anchor = PlacementPositions.Children.IndexOf((Button)sender);
        var bounds = WindowPlacementService.GetAnchorBounds(target, size, new Size(MinWidth, MinHeight), anchor);
        if (bounds is null)
        {
            PlacementError(UiText.DisplayTooSmall);
            return;
        }
        _isRestoringWindowPlacement = true;
        try
        {
            if (maximized) WindowState = WindowState.Normal;
            var old = WindowPlacementService.GetNativeBounds(this);
            if (old.IsEmpty || !WindowPlacementService.TryApplyBounds(this, bounds.Value))
            {
                if (!old.IsEmpty) WindowPlacementService.TryApplyBounds(this, old);
                if (maximized) WindowState = WindowState.Maximized;
                PlacementError(UiText.PlacementFailed);
                return;
            }
        }
        finally { _isRestoringWindowPlacement = false; }
        PlacementPopup.IsOpen = false;
        Editor.Focus();
        MarkUserPlacementChanged();
        await _saveGate.WaitAsync();
        try
        {
            if (_sessionEnding || _isClosing) return;
            if (_windowPlacementSavingBlocked)
                ReportPlacementWarning(UiText.PositionFileError);
            else
            {
                await SavePendingPlacementAsync();
            }
        }
        catch (Exception ex) when (IsStorageError(ex))
        {
            ReportPlacementWarning(ex.Message);
        }
        finally { _saveGate.Release(); }
    }
}
