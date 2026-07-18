using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using CodexUsageWidget.Views;

namespace CodexUsageWidget.Services;

public sealed class AppearanceSettingsController : IDisposable
{
    private readonly AppearanceSettingsWindow _settingsWindow;
    private readonly AppearanceSettingsPanel _panel;
    private readonly Border _windowShell;
    private readonly FrameworkElement _backgroundMediaContent;
    private readonly Border _backgroundDimLayer;
    private readonly IReadOnlyList<Border> _cards;
    private readonly IReadOnlyList<Button> _actionButtons;
    private readonly WidgetSettings _settings;
    private readonly Func<bool, Task> _setAutoHideEnabled;
    private readonly Action<bool> _setHideMediaWhenInactive;
    private readonly Action<bool> _setCaptureProtectionEnabled;
    private readonly Func<Window, Task> _chooseCodexPath;
    private readonly Action<bool> _visibilityChanged;
    private readonly DispatcherTimer _saveTimer;
    private bool _updatingControls;
    private bool _disposed;

    public AppearanceSettingsController(
        AppearanceSettingsWindow settingsWindow,
        Border windowShell,
        FrameworkElement backgroundMediaContent,
        Border backgroundDimLayer,
        IReadOnlyList<Border> cards,
        IReadOnlyList<Button> actionButtons,
        WidgetSettings settings,
        Func<bool, Task> setAutoHideEnabled,
        Action<bool> setHideMediaWhenInactive,
        Action<bool> setCaptureProtectionEnabled,
        Func<Window, Task> chooseCodexPath,
        Action<bool> visibilityChanged)
    {
        _settingsWindow = settingsWindow;
        _panel = settingsWindow.SettingsPanel;
        _windowShell = windowShell;
        _backgroundMediaContent = backgroundMediaContent;
        _backgroundDimLayer = backgroundDimLayer;
        _cards = cards;
        _actionButtons = actionButtons;
        _settings = settings;
        _setAutoHideEnabled = setAutoHideEnabled;
        _setHideMediaWhenInactive = setHideMediaWhenInactive;
        _setCaptureProtectionEnabled = setCaptureProtectionEnabled;
        _chooseCodexPath = chooseCodexPath;
        _visibilityChanged = visibilityChanged;
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
        _saveTimer.Tick += SaveTimer_Tick;

        InitializeControls();
        AttachEvents();
        ApplyAppearance();
    }

    public bool IsOpen => _settingsWindow.IsVisible;

    public void Toggle()
    {
        if (IsOpen)
        {
            Hide();
            return;
        }

        // Suspend edge auto-hide before showing the external settings window.
        // Otherwise a pending mouse-leave timer can hide the owner during Show(),
        // which also hides its newly opened owned window.
        _visibilityChanged(true);
        try
        {
            _settingsWindow.ShowForOwner();
        }
        catch
        {
            _visibilityChanged(false);
            throw;
        }
    }

    public void Hide()
    {
        if (_settingsWindow.IsVisible) _settingsWindow.Hide();
        _visibilityChanged(false);
    }

    public void UpdateTopmost(bool topmost) => _settingsWindow.UpdateTopmost(topmost);

    private void InitializeControls()
    {
        _updatingControls = true;
        _panel.WindowOpacitySlider.Value = Math.Clamp(_settings.GlassOpacity * 100, 20, 100);
        _panel.CardOpacitySlider.Value = Math.Clamp(_settings.CardOpacity * 100, 10, 100);
        _panel.GlassIntensitySlider.Value = Math.Clamp(_settings.BackgroundBlur / 24 * 100, 0, 100);
        _panel.BackgroundImageOpacitySlider.Value = Math.Clamp(_settings.BackgroundImageOpacity * 100, 0, 100);
        _panel.GlassEnabledCheckBox.IsChecked = _settings.GlassEnabled;
        _panel.EdgeAutoHideCheckBox.IsChecked = _settings.EdgeAutoHideEnabled;
        _panel.HideMediaWhenInactiveCheckBox.IsChecked = _settings.HideMediaWhenInactive;
        _panel.CaptureProtectionCheckBox.IsChecked = _settings.CaptureProtectionEnabled;
        UpdateValueLabels();
        _updatingControls = false;
    }

    private void AttachEvents()
    {
        _panel.WindowOpacitySlider.ValueChanged += AppearanceValueChanged;
        _panel.CardOpacitySlider.ValueChanged += AppearanceValueChanged;
        _panel.GlassIntensitySlider.ValueChanged += AppearanceValueChanged;
        _panel.BackgroundImageOpacitySlider.ValueChanged += AppearanceValueChanged;
        _panel.GlassEnabledCheckBox.Click += AppearanceValueChanged;
        _panel.EdgeAutoHideCheckBox.Click += EdgeAutoHideCheckBox_Click;
        _panel.HideMediaWhenInactiveCheckBox.Click += HideMediaWhenInactiveCheckBox_Click;
        _panel.CaptureProtectionCheckBox.Click += CaptureProtectionCheckBox_Click;
        _panel.CloseRequested += Panel_CloseRequested;
        _panel.ResetRequested += Panel_ResetRequested;
        _panel.CodexPathRequested += Panel_CodexPathRequested;
        _settingsWindow.HideRequested += SettingsWindow_HideRequested;
    }

    private void AppearanceValueChanged(object sender, RoutedEventArgs e)
    {
        if (_updatingControls) return;

        _settings.GlassOpacity = _panel.WindowOpacitySlider.Value / 100;
        _settings.CardOpacity = _panel.CardOpacitySlider.Value / 100;
        _settings.BackgroundBlur = _panel.GlassIntensitySlider.Value / 100 * 24;
        _settings.BackgroundImageOpacity = _panel.BackgroundImageOpacitySlider.Value / 100;
        _settings.GlassEnabled = _panel.GlassEnabledCheckBox.IsChecked == true;
        UpdateValueLabels();
        ApplyAppearance();
        ScheduleSave();
    }

    private async void EdgeAutoHideCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingControls) return;
        await _setAutoHideEnabled(_panel.EdgeAutoHideCheckBox.IsChecked == true);
        ScheduleSave();
    }

    private void HideMediaWhenInactiveCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingControls) return;
        var enabled = _panel.HideMediaWhenInactiveCheckBox.IsChecked == true;
        _settings.HideMediaWhenInactive = enabled;
        _setHideMediaWhenInactive(enabled);
        ScheduleSave();
    }

    private void CaptureProtectionCheckBox_Click(object sender, RoutedEventArgs e)
    {
        if (_updatingControls) return;
        var enabled = _panel.CaptureProtectionCheckBox.IsChecked == true;
        _settings.CaptureProtectionEnabled = enabled;
        _setCaptureProtectionEnabled(enabled);
        ScheduleSave();
    }

    private async void Panel_CodexPathRequested(object? sender, EventArgs e)
        => await _chooseCodexPath(_settingsWindow);

    private void Panel_CloseRequested(object? sender, EventArgs e) => Hide();
    private void SettingsWindow_HideRequested(object? sender, EventArgs e) => Hide();

    private void Panel_ResetRequested(object? sender, EventArgs e)
    {
        _settings.GlassOpacity = 0.88;
        _settings.CardOpacity = 0.78;
        _settings.BackgroundBlur = 16;
        _settings.BackgroundImageOpacity = 1;
        _settings.GlassEnabled = true;
        _settings.HideMediaWhenInactive = false;
        _settings.CaptureProtectionEnabled = true;
        _setHideMediaWhenInactive(false);
        _setCaptureProtectionEnabled(true);
        InitializeControls();
        ApplyAppearance();
        ScheduleSave();
    }

    private void ApplyAppearance()
    {
        _windowShell.Background = new SolidColorBrush(Color.FromArgb(
            ToByte(_settings.GlassOpacity * 255), 24, 29, 37));

        // The UI remains 0–100. The image reaches full opacity halfway through
        // the extended range; the upper half progressively removes the dimming
        // veil. At slider 100 the visible image luminance is about 50% higher
        // than the previous signed build, without washing the source image out.
        var extendedImageLevel = Math.Clamp(_settings.BackgroundImageOpacity, 0, 1) * 2.0;
        _backgroundMediaContent.Opacity = Math.Min(1, extendedImageLevel);
        _backgroundDimLayer.Opacity = extendedImageLevel <= 1
            ? 1
            : 1 - Math.Min(0.65, (extendedImageLevel - 1) * 0.65);

        var glassStrength = _settings.GlassEnabled
            ? Math.Clamp(_settings.BackgroundBlur / 24, 0, 1)
            : 0;
        var borderBrush = CreateGlassBorderBrush(glassStrength);

        foreach (var card in _cards)
        {
            card.Background = CreateCardBrush(_settings.CardOpacity, glassStrength);
            card.BorderBrush = borderBrush.Clone();
            card.Effect = CreateGlassEffect(glassStrength);
        }

        foreach (var button in _actionButtons)
        {
            button.Background = CreateCardBrush(_settings.CardOpacity, glassStrength);
            button.BorderBrush = borderBrush.Clone();
            button.Effect = CreateGlassEffect(glassStrength);
        }
    }

    private static Brush CreateCardBrush(double opacity, double glassStrength)
    {
        var alpha = ToByte(Math.Clamp(opacity, 0.1, 1) * 255);
        if (glassStrength <= 0.01)
        {
            return new SolidColorBrush(Color.FromArgb(alpha, 34, 41, 53));
        }

        return new LinearGradientBrush(
            new GradientStopCollection
            {
                new(Color.FromArgb(alpha,
                    ToByte(39 + glassStrength * 17),
                    ToByte(48 + glassStrength * 21),
                    ToByte(62 + glassStrength * 28)), 0),
                new(Color.FromArgb(alpha, 34, 41, 53), 0.46),
                new(Color.FromArgb(alpha,
                    ToByte(25 - glassStrength * 5),
                    ToByte(31 - glassStrength * 4),
                    ToByte(42 + glassStrength * 2)), 1),
            },
            new Point(0, 0),
            new Point(1, 1));
    }

    private static SolidColorBrush CreateGlassBorderBrush(double glassStrength)
        => new(Color.FromArgb(
            ToByte(48 + glassStrength * 112),
            ToByte(70 + glassStrength * 28),
            ToByte(82 + glassStrength * 34),
            ToByte(102 + glassStrength * 48)));

    private static Effect? CreateGlassEffect(double glassStrength)
        => glassStrength <= 0.01
            ? null
            : new DropShadowEffect
            {
                Color = Color.FromRgb(2, 5, 10),
                BlurRadius = 7 + glassStrength * 13,
                ShadowDepth = 2,
                Opacity = 0.10 + glassStrength * 0.20,
            };

    private void UpdateValueLabels()
    {
        _panel.WindowOpacityValueText.Text = $"{_panel.WindowOpacitySlider.Value:0}%";
        _panel.CardOpacityValueText.Text = $"{_panel.CardOpacitySlider.Value:0}%";
        _panel.GlassIntensityValueText.Text = $"{_panel.GlassIntensitySlider.Value:0}%";
        _panel.BackgroundImageValueText.Text = $"{_panel.BackgroundImageOpacitySlider.Value:0}%";
    }

    private void ScheduleSave()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveTimer_Tick(object? sender, EventArgs e)
    {
        _saveTimer.Stop();
        _settings.Save();
    }

    private static byte ToByte(double value)
        => (byte)Math.Clamp(Math.Round(value), byte.MinValue, byte.MaxValue);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _saveTimer.Stop();
        _saveTimer.Tick -= SaveTimer_Tick;
        _panel.WindowOpacitySlider.ValueChanged -= AppearanceValueChanged;
        _panel.CardOpacitySlider.ValueChanged -= AppearanceValueChanged;
        _panel.GlassIntensitySlider.ValueChanged -= AppearanceValueChanged;
        _panel.BackgroundImageOpacitySlider.ValueChanged -= AppearanceValueChanged;
        _panel.GlassEnabledCheckBox.Click -= AppearanceValueChanged;
        _panel.EdgeAutoHideCheckBox.Click -= EdgeAutoHideCheckBox_Click;
        _panel.HideMediaWhenInactiveCheckBox.Click -= HideMediaWhenInactiveCheckBox_Click;
        _panel.CaptureProtectionCheckBox.Click -= CaptureProtectionCheckBox_Click;
        _panel.CloseRequested -= Panel_CloseRequested;
        _panel.ResetRequested -= Panel_ResetRequested;
        _panel.CodexPathRequested -= Panel_CodexPathRequested;
        _settingsWindow.HideRequested -= SettingsWindow_HideRequested;
        _visibilityChanged(false);
        _settingsWindow.ClosePermanently();
    }
}
