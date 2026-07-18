using System.Windows;
using CodexUsageWidget.Models;

namespace CodexUsageWidget.Services;

public sealed class EdgeDockService
{
    private readonly double _snapDistance;
    private const double EdgeMargin = 8;

    public EdgeDockService(double snapDistance = 36)
    {
        _snapDistance = snapDistance;
    }

    public Rect GetDesktopBounds()
        => new(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

    public ScreenEdge? FindNearestEdge(Window window)
    {
        var distances = GetEdgeDistances(window);
        var nearest = distances.MinBy(pair => pair.Value);
        return nearest.Value <= _snapDistance ? nearest.Key : null;
    }

    public ScreenEdge FindClosestEdge(Window window)
        => GetEdgeDistances(window).MinBy(pair => pair.Value).Key;

    private Dictionary<ScreenEdge, double> GetEdgeDistances(Window window)
    {
        var desktop = GetDesktopBounds();
        return new Dictionary<ScreenEdge, double>
        {
            [ScreenEdge.Left] = Math.Abs(window.Left - desktop.Left),
            [ScreenEdge.Top] = Math.Abs(window.Top - desktop.Top),
            [ScreenEdge.Right] = Math.Abs(desktop.Right - (window.Left + window.ActualWidth)),
            [ScreenEdge.Bottom] = Math.Abs(desktop.Bottom - (window.Top + window.ActualHeight)),
        };
    }

    public Point GetDockedWindowPosition(Window window, ScreenEdge edge, Rect desktop)
    {
        var left = Math.Clamp(window.Left, desktop.Left, desktop.Right - window.ActualWidth);
        var top = Math.Clamp(window.Top, desktop.Top, desktop.Bottom - window.ActualHeight);

        return edge switch
        {
            ScreenEdge.Left => new Point(desktop.Left, top),
            ScreenEdge.Right => new Point(desktop.Right - window.ActualWidth, top),
            ScreenEdge.Top => new Point(left, desktop.Top),
            ScreenEdge.Bottom => new Point(left, desktop.Bottom - window.ActualHeight),
            _ => new Point(left, top),
        };
    }

    public Point GetTabPosition(
        Window window,
        ScreenEdge edge,
        Rect desktop,
        double tabWidth,
        double tabHeight)
    {
        var centerX = window.Left + window.ActualWidth / 2;
        var centerY = window.Top + window.ActualHeight / 2;

        return edge switch
        {
            ScreenEdge.Left => new Point(
                desktop.Left,
                Math.Clamp(centerY - tabHeight / 2, desktop.Top + EdgeMargin, desktop.Bottom - tabHeight - EdgeMargin)),
            ScreenEdge.Right => new Point(
                desktop.Right - tabWidth,
                Math.Clamp(centerY - tabHeight / 2, desktop.Top + EdgeMargin, desktop.Bottom - tabHeight - EdgeMargin)),
            ScreenEdge.Top => new Point(
                Math.Clamp(centerX - tabWidth / 2, desktop.Left + EdgeMargin, desktop.Right - tabWidth - EdgeMargin),
                desktop.Top),
            ScreenEdge.Bottom => new Point(
                Math.Clamp(centerX - tabWidth / 2, desktop.Left + EdgeMargin, desktop.Right - tabWidth - EdgeMargin),
                desktop.Bottom - tabHeight),
            _ => new Point(desktop.Left, desktop.Top),
        };
    }

    public Vector GetHiddenOffset(ScreenEdge edge, double distance = 44)
        => edge switch
        {
            ScreenEdge.Left => new Vector(-distance, 0),
            ScreenEdge.Right => new Vector(distance, 0),
            ScreenEdge.Top => new Vector(0, -distance),
            ScreenEdge.Bottom => new Vector(0, distance),
            _ => new Vector(0, 0),
        };
}
