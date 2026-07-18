using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CodexUsageWidget.Services;

public sealed class WindowDragController
{
    private readonly Window _window;
    private readonly Action _beforeDrag;
    private readonly Func<Task> _afterDrag;

    public WindowDragController(Window window, Action beforeDrag, Func<Task> afterDrag)
    {
        _window = window;
        _beforeDrag = beforeDrag;
        _afterDrag = afterDrag;
    }

    public async Task<bool> TryHandleAsync(MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed || IsInsideButton(e.OriginalSource))
        {
            return false;
        }

        _beforeDrag();
        try
        {
            _window.DragMove();
        }
        finally
        {
            await _afterDrag();
        }

        e.Handled = true;
        return true;
    }

    private static bool IsInsideButton(object sourceObject)
    {
        var source = sourceObject as DependencyObject;
        while (source is not null)
        {
            if (source is Button) return true;
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }
}
