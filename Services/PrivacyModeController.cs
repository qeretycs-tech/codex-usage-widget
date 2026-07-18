using System.Windows;
using System.Windows.Controls;

namespace CodexUsageWidget.Services;

public sealed class PrivacyModeController : IDisposable
{
    private readonly Window _window;
    private readonly Button _button;
    private readonly BackgroundMediaController _backgroundMedia;
    private readonly WidgetSettings _settings;
    private bool _inactiveHidden;
    private bool _disposed;

    public PrivacyModeController(
        Window window,
        Button button,
        BackgroundMediaController backgroundMedia,
        WidgetSettings settings)
    {
        _window = window;
        _button = button;
        _backgroundMedia = backgroundMedia;
        _settings = settings;
        _inactiveHidden = settings.HideMediaWhenInactive && !window.IsActive;

        _button.Click += PrivacyButton_Click;
        _window.Activated += Window_Activated;
        _window.Deactivated += Window_Deactivated;
        ApplyState();
    }

    public bool IsPrivacyActive => _settings.PrivacyModeEnabled || _inactiveHidden;

    public void ToggleManual()
    {
        _settings.PrivacyModeEnabled = !_settings.PrivacyModeEnabled;
        _settings.Save();
        ApplyState();
    }

    public void SetHideWhenInactive(bool enabled)
    {
        _settings.HideMediaWhenInactive = enabled;
        _inactiveHidden = enabled && !_window.IsActive;
        _settings.Save();
        ApplyState();
    }

    private void PrivacyButton_Click(object sender, RoutedEventArgs e)
        => ToggleManual();

    private void Window_Activated(object? sender, EventArgs e)
    {
        if (!_settings.HideMediaWhenInactive) return;
        _inactiveHidden = false;
        ApplyState();
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (!_settings.HideMediaWhenInactive) return;
        _inactiveHidden = true;
        ApplyState();
    }

    private void ApplyState()
    {
        var hidden = IsPrivacyActive;
        _backgroundMedia.SetPrivacyHidden(hidden);
        _button.Content = hidden ? "显示背景" : "隐私模式";
        _button.ToolTip = hidden
            ? "恢复私人背景 · 快捷键 Ctrl+Alt+H"
            : "隐藏私人背景 · 快捷键 Ctrl+Alt+H";
        _button.Opacity = hidden ? 0.72 : 1;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _button.Click -= PrivacyButton_Click;
        _window.Activated -= Window_Activated;
        _window.Deactivated -= Window_Deactivated;
    }
}
