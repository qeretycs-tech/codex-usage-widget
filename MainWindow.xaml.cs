using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using CodexUsageWidget.Models;
using CodexUsageWidget.Services;
using CodexUsageWidget.Views;

namespace CodexUsageWidget;

public partial class MainWindow : Window
{
    private readonly WidgetSettings _settings;
    private CodexAppServerClient _client;
    private readonly DispatcherTimer _refreshTimer;
    private readonly EdgeAutoHideController _autoHideController;
    private readonly WindowDragController _windowDragController;
    private readonly WindowResizeController _windowResizeController;
    private readonly BackgroundMediaController _backgroundMediaController;
    private readonly DefaultBackgroundController _defaultBackgroundController;
    private readonly BackgroundMediaMenuController _backgroundMediaMenuController;
    private readonly PrivacyModeController _privacyModeController;
    private readonly PrivacyHotkeyController _privacyHotkeyController;
    private readonly ScreenCaptureProtectionController _captureProtectionController;
    private readonly CodexPathSelectionService _codexPathSelectionService;
    private readonly AppearanceSettingsController _appearanceSettingsController;
    private readonly UsageSnapshot? _demoSnapshot;
    private IReadOnlyList<DailyTokenUsage> _dailyUsage = Array.Empty<DailyTokenUsage>();
    private bool _refreshInProgress;

    public MainWindow()
    {
        InitializeComponent();
        _demoSnapshot = DemoUsageSnapshotFactory.CreateIfRequested();
        _settings = WidgetSettings.Load();
        Width = Math.Max(MinWidth, _settings.WindowWidth);
        Height = Math.Max(MinHeight, _settings.WindowHeight);
        Topmost = _settings.AlwaysOnTop;
        UpdatePinButton();
        _client = new CodexAppServerClient(_settings.CodexPath);
        _autoHideController = new EdgeAutoHideController(this, _settings);
        _windowDragController = new WindowDragController(
            this,
            _autoHideController.BeginDrag,
            _autoHideController.CompleteDragAsync);
        _windowResizeController = new WindowResizeController(
            this,
            _autoHideController.BeginResize,
            () =>
            {
                _autoHideController.CompleteResize();
                _settings.WindowWidth = ActualWidth;
                _settings.WindowHeight = ActualHeight;
                _settings.Save();
            });
        var backgroundImageController = new BackgroundImageController(
            BackgroundImageSurface,
            BackgroundImageBrush);
        var backgroundVideoController = new BackgroundVideoController(
            this,
            BackgroundVideoSurface);
        _backgroundMediaController = new BackgroundMediaController(
            this,
            BackgroundMediaLayer,
            backgroundImageController,
            backgroundVideoController,
            _settings);
        _backgroundMediaController.ApplySavedBackground();
        _defaultBackgroundController = new DefaultBackgroundController(
            this,
            _backgroundMediaController,
            _settings);
        _backgroundMediaMenuController = new BackgroundMediaMenuController(
            BackgroundButton,
            _defaultBackgroundController,
            _backgroundMediaController.ChooseBackground);
        _privacyModeController = new PrivacyModeController(
            this,
            PrivacyButton,
            _backgroundMediaController,
            _settings);
        _privacyHotkeyController = new PrivacyHotkeyController(
            this,
            _privacyModeController.ToggleManual);
        _captureProtectionController = new ScreenCaptureProtectionController(
            this,
            _settings.CaptureProtectionEnabled);
        _codexPathSelectionService = new CodexPathSelectionService();
        var appearanceSettingsWindow = new AppearanceSettingsWindow(this);
        _appearanceSettingsController = new AppearanceSettingsController(
            appearanceSettingsWindow,
            WindowShell,
            BackgroundMediaContent,
            BackgroundDimLayer,
            new[]
            {
                PrimaryQuotaCard,
                SecondaryQuotaCard,
                LifetimeTokenCard,
                LatestDayTokenCard,
                WeekTokenCard,
                UsageChartCard,
            },
            new[]
            {
                RefreshButton,
                PrivacyButton,
                BackgroundButton,
            },
            _settings,
            async enabled =>
            {
                await _autoHideController.SetEnabledAsync(enabled);
                UpdateAutoHideButton();
            },
            _privacyModeController.SetHideWhenInactive,
            enabled => _captureProtectionController.SetEnabled(enabled),
            ChooseCodexPathAsync,
            _autoHideController.SetExternalInteractionActive);
        UpdateAutoHideButton();

        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _refreshTimer.Tick += async (_, _) => await RefreshAsync();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left + 16, workArea.Right - ActualWidth - 18);
        Top = Math.Max(workArea.Top + 16, workArea.Bottom - ActualHeight - 18);
        _autoHideController.UpdateTopmost(Topmost);
        _appearanceSettingsController.UpdateTopmost(Topmost);

        if (_demoSnapshot is not null)
        {
            ApplySnapshot(_demoSnapshot);
            ErrorOverlay.Visibility = Visibility.Collapsed;
            HeaderStatusText.Text = "演示数据 · 不含账户信息";
            StatusDot.Fill = (Brush)FindResource("AccentBrush");
            FooterStatusText.Text = "公开截图模式";
            return;
        }

        _refreshTimer.Start();
        await RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        if (_demoSnapshot is not null)
        {
            ApplySnapshot(_demoSnapshot);
            return;
        }

        if (_refreshInProgress) return;
        _refreshInProgress = true;
        RefreshButton.IsEnabled = false;
        HeaderStatusText.Text = "正在刷新…";
        StatusDot.Fill = (Brush)FindResource("WarningBrush");

        try
        {
            var snapshot = await _client.FetchUsageAsync();
            ApplySnapshot(snapshot);
            ErrorOverlay.Visibility = Visibility.Collapsed;
            HeaderStatusText.Text = "实时数据已连接";
            StatusDot.Fill = (Brush)FindResource("AccentBrush");
            FooterStatusText.Text = $"更新于 {DateTime.Now:HH:mm:ss}";
        }
        catch (Exception ex)
        {
            ErrorOverlay.Visibility = Visibility.Visible;
            ErrorText.Text = FriendlyError(ex);
            HeaderStatusText.Text = "连接失败";
            StatusDot.Fill = (Brush)FindResource("DangerBrush");
            FooterStatusText.Text = "点击刷新重试";
        }
        finally
        {
            RefreshButton.IsEnabled = true;
            _refreshInProgress = false;
        }
    }

    private void ApplySnapshot(UsageSnapshot snapshot)
    {
        AccountPlanText.Text = snapshot.AccountPlan;

        var quotas = new[] { snapshot.PrimaryQuota, snapshot.SecondaryQuota }
            .Where(quota => quota is not null)
            .Cast<QuotaWindow>()
            .OrderBy(quota => quota.WindowDurationMins)
            .ToArray();

        if (quotas.Length > 0)
        {
            ApplyQuota(quotas[0], PrimaryQuotaLabel, PrimaryRemainingText, PrimaryUsedText, PrimaryFillColumn, PrimaryEmptyColumn, PrimaryFill, PrimaryResetText);
            PrimaryQuotaCard.Visibility = Visibility.Visible;
        }
        else
        {
            PrimaryQuotaCard.Visibility = Visibility.Collapsed;
        }

        if (quotas.Length > 1)
        {
            ApplyQuota(quotas[1], SecondaryQuotaLabel, SecondaryRemainingText, SecondaryUsedText, SecondaryFillColumn, SecondaryEmptyColumn, SecondaryFill, SecondaryResetText);
            SecondaryQuotaCard.Visibility = Visibility.Visible;
        }
        else
        {
            SecondaryQuotaCard.Visibility = Visibility.Collapsed;
        }

        if (quotas.Length == 1)
        {
            PrimaryQuotaCard.SetValue(Grid.ColumnSpanProperty, 3);
        }
        else
        {
            PrimaryQuotaCard.ClearValue(Grid.ColumnSpanProperty);
        }

        ResetCreditsBadge.Visibility = snapshot.AvailableResetCredits > 0 && quotas.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        ResetCreditsText.Text = $"可用重置 × {snapshot.AvailableResetCredits}";

        LifetimeTokensText.Text = FormatTokens(snapshot.LifetimeTokens);

        var latest = snapshot.DailyUsage.LastOrDefault();
        LatestDayLabel.Text = latest is null ? "最近一天" : $"最近一天 · {latest.Date:MM/dd}";
        LatestDayTokensText.Text = latest is null ? "0" : FormatTokens(latest.Tokens);

        var today = DateOnly.FromDateTime(DateTime.Today);
        var sevenDaysAgo = today.AddDays(-6);
        var weeklyTokens = snapshot.DailyUsage
            .Where(item => item.Date >= sevenDaysAgo && item.Date <= today)
            .Sum(item => item.Tokens);
        WeekTokensText.Text = FormatTokens(weeklyTokens);

        _dailyUsage = snapshot.DailyUsage;
        DrawUsageChart();
    }

    private void ApplyQuota(
        QuotaWindow quota,
        TextBlock label,
        TextBlock remainingText,
        TextBlock usedText,
        ColumnDefinition fillColumn,
        ColumnDefinition emptyColumn,
        Border fill,
        TextBlock resetText)
    {
        var remaining = Math.Clamp(100 - quota.UsedPercent, 0, 100);
        label.Text = QuotaLabel(quota.WindowDurationMins);
        remainingText.Text = $"{remaining:0}%";
        usedText.Text = $"已用 {quota.UsedPercent:0}%";
        fillColumn.Width = new GridLength(Math.Max(0.01, remaining), GridUnitType.Star);
        emptyColumn.Width = new GridLength(Math.Max(0.01, 100 - remaining), GridUnitType.Star);
        fill.Background = remaining switch
        {
            <= 15 => (Brush)FindResource("DangerBrush"),
            <= 35 => (Brush)FindResource("WarningBrush"),
            _ => (Brush)FindResource("AccentBrush"),
        };
        resetText.Text = quota.ResetsAt is null
            ? "重置时间未提供"
            : $"{RelativeReset(quota.ResetsAt.Value)} · {quota.ResetsAt.Value:MM/dd HH:mm} 重置";
    }

    private void DrawUsageChart()
    {
        UsageChart.Children.Clear();
        if (UsageChart.ActualWidth <= 1 || UsageChart.ActualHeight <= 1) return;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstDay = today.AddDays(-13);
        var values = Enumerable.Range(0, 14)
            .Select(offset => firstDay.AddDays(offset))
            .Select(date => new DailyTokenUsage(
                date,
                _dailyUsage.FirstOrDefault(item => item.Date == date)?.Tokens ?? 0))
            .ToArray();

        var max = Math.Max(1, values.Max(item => item.Tokens));
        var width = UsageChart.ActualWidth;
        var height = UsageChart.ActualHeight;
        var baseline = height - 3;
        var gap = 5.0;
        var barWidth = Math.Max(4, (width - gap * (values.Length - 1)) / values.Length);
        var accent = (Brush)FindResource("AccentBrush");
        var muted = new SolidColorBrush(Color.FromArgb(140, 102, 116, 139));
        muted.Freeze();
        var latestNonZeroIndex = Array.FindLastIndex(values, item => item.Tokens > 0);

        for (var index = 0; index < values.Length; index++)
        {
            var item = values[index];
            var barHeight = item.Tokens == 0 ? 2 : Math.Max(5, item.Tokens / (double)max * (height - 11));
            var bar = new Rectangle
            {
                Width = barWidth,
                Height = barHeight,
                RadiusX = Math.Min(4, barWidth / 2),
                RadiusY = Math.Min(4, barWidth / 2),
                Fill = index == latestNonZeroIndex ? accent : muted,
                ToolTip = $"{item.Date:yyyy-MM-dd}\n{item.Tokens:N0} tokens",
            };
            Canvas.SetLeft(bar, index * (barWidth + gap));
            Canvas.SetTop(bar, baseline - barHeight);
            UsageChart.Children.Add(bar);
        }

        ChartStartDateText.Text = firstDay.ToString("MM/dd", CultureInfo.InvariantCulture);
        ChartEndDateText.Text = today.ToString("MM/dd", CultureInfo.InvariantCulture);
        ChartPeakText.Text = $"峰值 {FormatTokens(max)} / 天";
    }

    private static string QuotaLabel(int durationMins)
    {
        if (durationMins == 300) return "5 小时额度";
        if (durationMins == 10080) return "每周额度";
        if (durationMins >= 1440 && durationMins % 1440 == 0) return $"{durationMins / 1440} 天额度";
        if (durationMins >= 60 && durationMins % 60 == 0) return $"{durationMins / 60} 小时额度";
        return "Codex 额度";
    }

    private static string RelativeReset(DateTimeOffset reset)
    {
        var remaining = reset - DateTimeOffset.Now;
        if (remaining <= TimeSpan.Zero) return "即将更新";
        if (remaining.TotalDays >= 1) return $"还剩 {(int)remaining.TotalDays} 天 {remaining.Hours} 小时";
        if (remaining.TotalHours >= 1) return $"还剩 {(int)remaining.TotalHours} 小时 {remaining.Minutes} 分";
        return $"还剩 {Math.Max(1, remaining.Minutes)} 分钟";
    }

    private static string FormatTokens(long value)
    {
        var abs = Math.Abs((double)value);
        if (abs >= 1_000_000_000) return $"{value / 1_000_000_000d:0.00}B";
        if (abs >= 1_000_000) return $"{value / 1_000_000d:0.0}M";
        if (abs >= 1_000) return $"{value / 1_000d:0.0}K";
        return value.ToString("N0", CultureInfo.InvariantCulture);
    }

    private static string FriendlyError(Exception exception)
    {
        var message = exception.GetBaseException().Message;
        if (message.Contains("authentication required", StringComparison.OrdinalIgnoreCase))
            return "当前 Codex 尚未使用 ChatGPT 账号登录。请先在 Codex 中完成登录，再点击刷新。";
        if (message.Contains("Access is denied", StringComparison.OrdinalIgnoreCase) || message.Contains("拒绝访问", StringComparison.OrdinalIgnoreCase))
            return "Windows 阻止了 Codex CLI 启动。请点击“设置路径”，选择已安装 Codex 的 codex.exe。";
        if (message.Contains("No such file", StringComparison.OrdinalIgnoreCase) || message.Contains("找不到", StringComparison.OrdinalIgnoreCase))
            return "没有找到 Codex CLI。请确认 Codex 已安装，或点击“设置路径”手动选择 codex.exe。";
        return message.Length > 260 ? message[..260] + "…" : message;
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async Task ChooseCodexPathAsync(Window owner)
    {
        var path = _codexPathSelectionService.Choose(owner);
        if (path is null) return;

        _settings.CodexPath = path;
        _settings.Save();
        await _client.DisposeAsync();
        _client = new CodexAppServerClient(_settings.CodexPath);
        await RefreshAsync();
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        _settings.AlwaysOnTop = Topmost;
        _settings.Save();
        _autoHideController.UpdateTopmost(Topmost);
        _appearanceSettingsController.UpdateTopmost(Topmost);
        UpdatePinButton();
    }

    private void AppearanceButton_Click(object sender, RoutedEventArgs e)
        => _appearanceSettingsController.Toggle();

    private async void AutoHideButton_Click(object sender, RoutedEventArgs e)
    {
        _appearanceSettingsController.Hide();
        await _autoHideController.CollapseNowAsync();
        UpdateAutoHideButton();
    }

    private void UpdateAutoHideButton()
    {
        if (AutoHideButton is null) return;
        AutoHideButton.Opacity = 1;
        AutoHideButton.ToolTip = _autoHideController.Enabled
            ? "立即收起到最近边缘 · 自动隐藏已开启"
            : "立即收起到最近边缘 · 点击后会重新开启自动隐藏";
    }

    private void UpdatePinButton()
    {
        if (PinButton is null) return;
        PinButton.Opacity = Topmost ? 1 : 0.48;
        PinButton.ToolTip = Topmost ? "取消置顶" : "保持置顶";
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private async void TitleBar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        => await _windowDragController.TryHandleAsync(e);

    private void UsageChart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawUsageChart();

    private async void Window_Closed(object? sender, EventArgs e)
    {
        _refreshTimer.Stop();
        _privacyHotkeyController.Dispose();
        _captureProtectionController.Dispose();
        _windowResizeController.Dispose();
        _appearanceSettingsController.Dispose();
        _privacyModeController.Dispose();
        _backgroundMediaMenuController.Dispose();
        _backgroundMediaController.Dispose();
        _autoHideController.Dispose();
        await _client.DisposeAsync();
    }

}
