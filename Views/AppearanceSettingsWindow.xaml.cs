using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CodexUsageWidget.Views;

public partial class AppearanceSettingsWindow : Window
{
    private readonly Window _ownerWindow;
    private bool _hasUserPosition;
    private bool _allowClose;

    public AppearanceSettingsWindow(Window ownerWindow)
    {
        InitializeComponent();
        _ownerWindow = ownerWindow;
        Topmost = ownerWindow.Topmost;
        Panel.DragSurface.PreviewMouseLeftButtonDown += DragSurface_PreviewMouseLeftButtonDown;
    }

    public AppearanceSettingsPanel SettingsPanel => Panel;
    public event EventHandler? HideRequested;

    public void ShowForOwner()
    {
        // WPF does not allow assigning an owner before that owner has been shown.
        // This window is constructed together with MainWindow, so establish the
        // ownership relationship lazily on the first user-initiated open.
        if (Owner is null && _ownerWindow.IsLoaded)
        {
            Owner = _ownerWindow;
        }

        Topmost = _ownerWindow.Topmost;
        if (!IsVisible)
        {
            Show();
            UpdateLayout();
            if (!_hasUserPosition) PositionNextToOwner();
        }

        Activate();
    }

    public void UpdateTopmost(bool topmost) => Topmost = topmost;

    public void ClosePermanently()
    {
        _allowClose = true;
        Panel.DragSurface.PreviewMouseLeftButtonDown -= DragSurface_PreviewMouseLeftButtonDown;
        Close();
    }

    private void DragSurface_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || IsInsideButton(e.OriginalSource as DependencyObject)) return;

        if (e.ClickCount == 2)
        {
            _hasUserPosition = false;
            PositionNextToOwner();
            e.Handled = true;
            return;
        }

        try
        {
            DragMove();
            _hasUserPosition = true;
        }
        catch (InvalidOperationException)
        {
            // The mouse may have been released between the event and DragMove.
        }

        e.Handled = true;
    }

    private void PositionNextToOwner()
    {
        var desktop = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        var width = ActualWidth > 1 ? ActualWidth : Width;
        var height = ActualHeight > 1 ? ActualHeight : 430;
        var preferredLeft = _ownerWindow.Left - width - 12;
        if (preferredLeft < desktop.Left + 8)
        {
            preferredLeft = _ownerWindow.Left + _ownerWindow.ActualWidth + 12;
        }

        Left = Math.Clamp(preferredLeft, desktop.Left + 8, desktop.Right - width - 8);
        Top = Math.Clamp(_ownerWindow.Top + 54, desktop.Top + 8, desktop.Bottom - height - 8);
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is Button) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        HideRequested?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_allowClose) return;
        e.Cancel = true;
        HideRequested?.Invoke(this, EventArgs.Empty);
    }
}
