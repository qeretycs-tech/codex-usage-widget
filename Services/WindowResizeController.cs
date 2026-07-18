using System.Windows;
using System.Windows.Input;

namespace CodexUsageWidget.Services;

public sealed class WindowResizeController : IDisposable
{
    [Flags]
    private enum ResizeEdge
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8,
    }

    private readonly Window _window;
    private readonly Action _resizeStarted;
    private readonly Action _resizeCompleted;
    private readonly double _borderInset;
    private readonly double _hitThickness;
    private ResizeEdge _activeEdge;
    private Point _pointerStart;
    private Rect _windowStart;
    private bool _isResizing;
    private bool _disposed;

    public WindowResizeController(
        Window window,
        Action resizeStarted,
        Action resizeCompleted,
        double borderInset = 12,
        double hitThickness = 7)
    {
        _window = window;
        _resizeStarted = resizeStarted;
        _resizeCompleted = resizeCompleted;
        _borderInset = borderInset;
        _hitThickness = hitThickness;

        _window.PreviewMouseMove += Window_PreviewMouseMove;
        _window.PreviewMouseLeftButtonDown += Window_PreviewMouseLeftButtonDown;
        _window.PreviewMouseLeftButtonUp += Window_PreviewMouseLeftButtonUp;
        _window.LostMouseCapture += Window_LostMouseCapture;
        _window.MouseLeave += Window_MouseLeave;
    }

    private void Window_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_isResizing)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                ApplyResize(GetAbsolutePointer(e));
                e.Handled = true;
            }
            else
            {
                CompleteResize();
            }
            return;
        }

        _window.Cursor = CursorFor(HitTestEdge(e.GetPosition(_window)));
    }

    private void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left) return;

        var edge = HitTestEdge(e.GetPosition(_window));
        if (edge == ResizeEdge.None) return;

        _activeEdge = edge;
        _pointerStart = GetAbsolutePointer(e);
        _windowStart = new Rect(_window.Left, _window.Top, _window.ActualWidth, _window.ActualHeight);
        _isResizing = true;
        _resizeStarted();
        _window.CaptureMouse();
        e.Handled = true;
    }

    private void Window_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isResizing) return;
        CompleteResize();
        e.Handled = true;
    }

    private void Window_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_isResizing) CompleteResize(releaseCapture: false);
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isResizing) _window.Cursor = Cursors.Arrow;
    }

    private void ApplyResize(Point currentPointer)
    {
        var dx = currentPointer.X - _pointerStart.X;
        var dy = currentPointer.Y - _pointerStart.Y;
        var left = _windowStart.Left;
        var top = _windowStart.Top;
        var width = _windowStart.Width;
        var height = _windowStart.Height;

        if (_activeEdge.HasFlag(ResizeEdge.Left))
        {
            width = Math.Max(_window.MinWidth, _windowStart.Width - dx);
            left = _windowStart.Right - width;
        }
        else if (_activeEdge.HasFlag(ResizeEdge.Right))
        {
            width = Math.Max(_window.MinWidth, _windowStart.Width + dx);
        }

        if (_activeEdge.HasFlag(ResizeEdge.Top))
        {
            height = Math.Max(_window.MinHeight, _windowStart.Height - dy);
            top = _windowStart.Bottom - height;
        }
        else if (_activeEdge.HasFlag(ResizeEdge.Bottom))
        {
            height = Math.Max(_window.MinHeight, _windowStart.Height + dy);
        }

        _window.Left = left;
        _window.Top = top;
        _window.Width = width;
        _window.Height = height;
    }

    private Point GetAbsolutePointer(MouseEventArgs e)
    {
        var local = e.GetPosition(_window);
        return new Point(_window.Left + local.X, _window.Top + local.Y);
    }

    private ResizeEdge HitTestEdge(Point point)
    {
        var left = Math.Abs(point.X - _borderInset) <= _hitThickness;
        var right = Math.Abs(point.X - (_window.ActualWidth - _borderInset)) <= _hitThickness;
        var top = Math.Abs(point.Y - _borderInset) <= _hitThickness;
        var bottom = Math.Abs(point.Y - (_window.ActualHeight - _borderInset)) <= _hitThickness;
        var edge = ResizeEdge.None;
        if (left) edge |= ResizeEdge.Left;
        if (right) edge |= ResizeEdge.Right;
        if (top) edge |= ResizeEdge.Top;
        if (bottom) edge |= ResizeEdge.Bottom;
        return edge;
    }

    private static Cursor CursorFor(ResizeEdge edge)
        => edge switch
        {
            ResizeEdge.Left or ResizeEdge.Right => Cursors.SizeWE,
            ResizeEdge.Top or ResizeEdge.Bottom => Cursors.SizeNS,
            ResizeEdge.Left | ResizeEdge.Top or ResizeEdge.Right | ResizeEdge.Bottom => Cursors.SizeNWSE,
            ResizeEdge.Right | ResizeEdge.Top or ResizeEdge.Left | ResizeEdge.Bottom => Cursors.SizeNESW,
            _ => Cursors.Arrow,
        };

    private void CompleteResize(bool releaseCapture = true)
    {
        if (!_isResizing) return;
        _isResizing = false;
        _activeEdge = ResizeEdge.None;
        if (releaseCapture && _window.IsMouseCaptured) _window.ReleaseMouseCapture();
        _resizeCompleted();
        _window.Cursor = Cursors.Arrow;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        CompleteResize();
        _window.PreviewMouseMove -= Window_PreviewMouseMove;
        _window.PreviewMouseLeftButtonDown -= Window_PreviewMouseLeftButtonDown;
        _window.PreviewMouseLeftButtonUp -= Window_PreviewMouseLeftButtonUp;
        _window.LostMouseCapture -= Window_LostMouseCapture;
        _window.MouseLeave -= Window_MouseLeave;
    }
}
