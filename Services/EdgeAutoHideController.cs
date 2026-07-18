using System.Windows;
using System.Windows.Threading;
using CodexUsageWidget.Animations;
using CodexUsageWidget.Models;
using CodexUsageWidget.Views;

namespace CodexUsageWidget.Services;

public sealed class EdgeAutoHideController : IDisposable
{
    private readonly Window _mainWindow;
    private readonly WidgetSettings _settings;
    private readonly EdgeDockService _dockService = new();
    private readonly WindowSlideAnimator _slideAnimator = new();
    private readonly EdgeTabWindow _edgeTab = new();
    private readonly DispatcherTimer _hoverRevealTimer;
    private readonly DispatcherTimer _collapseTimer;
    private ScreenEdge? _dockedEdge;
    private Rect _desktopBounds;
    private Point _dockedPosition;
    private bool _isHidden;
    private bool _isDragging;
    private bool _animationInProgress;
    private bool _externalInteractionActive;
    private bool _disposed;

    public EdgeAutoHideController(Window mainWindow, WidgetSettings settings)
    {
        _mainWindow = mainWindow;
        _settings = settings;

        _hoverRevealTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(480) };
        _hoverRevealTimer.Tick += HoverRevealTimer_Tick;
        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(780) };
        _collapseTimer.Tick += CollapseTimer_Tick;

        _edgeTab.RevealRequested += EdgeTab_RevealRequested;
        _edgeTab.HoverStarted += EdgeTab_HoverStarted;
        _edgeTab.HoverEnded += EdgeTab_HoverEnded;
        _mainWindow.MouseEnter += MainWindow_MouseEnter;
        _mainWindow.MouseLeave += MainWindow_MouseLeave;
    }

    public bool Enabled => _settings.EdgeAutoHideEnabled;
    public bool IsDocked => _dockedEdge is not null;
    public bool IsHidden => _isHidden;

    public void BeginDrag()
    {
        _isDragging = true;
        StopTimers();
    }

    public void BeginResize()
    {
        _isDragging = true;
        StopTimers();
        if (IsDocked) Undock();
    }

    public void CompleteResize() => _isDragging = false;

    public async Task CompleteDragAsync()
    {
        _isDragging = false;
        if (!Enabled)
        {
            Undock();
            return;
        }

        var edge = _dockService.FindNearestEdge(_mainWindow);
        if (edge is null)
        {
            Undock();
            return;
        }

        _dockedEdge = edge;
        _desktopBounds = _dockService.GetDesktopBounds();
        _dockedPosition = _dockService.GetDockedWindowPosition(_mainWindow, edge.Value, _desktopBounds);
        await CollapseToEdgeAsync();
    }

    public async Task SetEnabledAsync(bool enabled)
    {
        _settings.EdgeAutoHideEnabled = enabled;
        _settings.Save();

        if (!enabled)
        {
            if (_isHidden) await RevealAsync(true);
            Undock();
        }
    }

    public async Task CollapseNowAsync()
    {
        if (_animationInProgress || !_mainWindow.IsVisible) return;

        if (!Enabled)
        {
            _settings.EdgeAutoHideEnabled = true;
            _settings.Save();
        }

        StopTimers();
        _dockedEdge ??= _dockService.FindClosestEdge(_mainWindow);
        _desktopBounds = _dockService.GetDesktopBounds();
        _dockedPosition = _dockService.GetDockedWindowPosition(
            _mainWindow,
            _dockedEdge.Value,
            _desktopBounds);
        await CollapseToEdgeAsync();
    }

    public void UpdateTopmost(bool topmost) => _edgeTab.SetTopmost(topmost);

    public void SetExternalInteractionActive(bool active)
    {
        _externalInteractionActive = active;
        if (active)
        {
            _collapseTimer.Stop();
        }
        else if (IsDocked && !_isHidden && !_mainWindow.IsMouseOver)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    private async Task CollapseToEdgeAsync()
    {
        if (_dockedEdge is null || _isHidden || _animationInProgress || !_mainWindow.IsVisible) return;

        _animationInProgress = true;
        try
        {
            _mainWindow.Left = _dockedPosition.X;
            _mainWindow.Top = _dockedPosition.Y;
            var offset = _dockService.GetHiddenOffset(_dockedEdge.Value);
            var hiddenPosition = new Point(_dockedPosition.X + offset.X, _dockedPosition.Y + offset.Y);
            await _slideAnimator.SlideToAsync(_mainWindow, hiddenPosition, TimeSpan.FromMilliseconds(155));

            _mainWindow.Hide();
            _mainWindow.Left = _dockedPosition.X;
            _mainWindow.Top = _dockedPosition.Y;
            ShowEdgeTab();
            _isHidden = true;
        }
        finally
        {
            _animationInProgress = false;
        }
    }

    private async Task RevealAsync(bool activate)
    {
        if (_dockedEdge is null || !_isHidden || _animationInProgress) return;

        StopTimers();
        _animationInProgress = true;
        try
        {
            _edgeTab.Hide();
            var offset = _dockService.GetHiddenOffset(_dockedEdge.Value);
            _mainWindow.Left = _dockedPosition.X + offset.X;
            _mainWindow.Top = _dockedPosition.Y + offset.Y;
            _mainWindow.Show();
            _isHidden = false;
            await _slideAnimator.SlideToAsync(_mainWindow, _dockedPosition, TimeSpan.FromMilliseconds(190));

            if (activate)
            {
                _mainWindow.Activate();
            }
            else if (!_mainWindow.IsMouseOver)
            {
                _collapseTimer.Start();
            }
        }
        finally
        {
            _animationInProgress = false;
        }
    }

    private void ShowEdgeTab()
    {
        if (_dockedEdge is null) return;

        _edgeTab.Configure(_dockedEdge.Value, _mainWindow.Topmost);
        var position = _dockService.GetTabPosition(
            _mainWindow,
            _dockedEdge.Value,
            _desktopBounds,
            _edgeTab.Width,
            _edgeTab.Height);
        _edgeTab.Left = position.X;
        _edgeTab.Top = position.Y;
        _edgeTab.Show();
    }

    private void Undock()
    {
        StopTimers();
        _edgeTab.Hide();
        _dockedEdge = null;
        _isHidden = false;
    }

    private void EdgeTab_HoverStarted(object? sender, EventArgs e)
    {
        if (_settings.RevealOnHover)
        {
            _hoverRevealTimer.Stop();
            _hoverRevealTimer.Start();
        }
    }

    private void EdgeTab_HoverEnded(object? sender, EventArgs e)
        => _hoverRevealTimer.Stop();

    private async void EdgeTab_RevealRequested(object? sender, EventArgs e)
        => await RevealAsync(true);

    private async void HoverRevealTimer_Tick(object? sender, EventArgs e)
    {
        _hoverRevealTimer.Stop();
        await RevealAsync(false);
    }

    private void MainWindow_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        => _collapseTimer.Stop();

    private void MainWindow_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (IsDocked && !_isHidden && !_isDragging && !_animationInProgress && !_externalInteractionActive)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    private async void CollapseTimer_Tick(object? sender, EventArgs e)
    {
        _collapseTimer.Stop();
        if (!_mainWindow.IsMouseOver && !_externalInteractionActive)
        {
            await CollapseToEdgeAsync();
        }
    }

    private void StopTimers()
    {
        _hoverRevealTimer.Stop();
        _collapseTimer.Stop();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopTimers();
        _edgeTab.RevealRequested -= EdgeTab_RevealRequested;
        _edgeTab.HoverStarted -= EdgeTab_HoverStarted;
        _edgeTab.HoverEnded -= EdgeTab_HoverEnded;
        _mainWindow.MouseEnter -= MainWindow_MouseEnter;
        _mainWindow.MouseLeave -= MainWindow_MouseLeave;
        _edgeTab.Close();
    }
}
