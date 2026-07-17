using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using CodexUsageWidget.Models;
using CodexUsageWidget.Services;
using Microsoft.Win32;

namespace CodexUsageWidget;

public partial class MainWindow : Window
{
    private const string DeveloperProfileUrl = "https://github.com/qeretycs-tech";
    private const int ChartDayCount = 14;

    private sealed record ThemePalette(
        Color Window,
        Color Card,
        Color CardHover,
        Color Border,
        Color Muted,
        Color Accent,
        Color Secondary);

    private static readonly IReadOnlyDictionary<string, ThemePalette> ThemePalettes =
        new Dictionary<string, ThemePalette>(StringComparer.OrdinalIgnoreCase)
        {
            ["deep-space"] = new(
                Hex("#181D25"), Hex("#222935"), Hex("#28313F"), Hex("#343D4C"),
                Hex("#91A0B5"), Hex("#63D6AE"), Hex("#A697FF")),
            ["ocean"] = new(
                Hex("#0C1B25"), Hex("#15303B"), Hex("#1C3B48"), Hex("#315462"),
                Hex("#8FB2BF"), Hex("#55D6C8"), Hex("#64B5F6")),
            ["violet"] = new(
                Hex("#1C1528"), Hex("#2A2039"), Hex("#352949"), Hex("#514165"),
                Hex("#B3A4C5"), Hex("#C5A6FF"), Hex("#FF8FCE")),
            ["amber"] = new(
                Hex("#251A10"), Hex("#34271A"), Hex("#403120"), Hex("#614B31"),
                Hex("#C3AE93"), Hex("#FFC66D"), Hex("#FF9388")),
        };

    private readonly WidgetSettings _settings;
    private readonly DispatcherTimer _refreshTimer;
    private readonly DispatcherTimer _settingsSaveTimer;
    private CodexAppServerClient _client;
    private IReadOnlyList<DailyTokenUsage> _dailyUsage = Array.Empty<DailyTokenUsage>();
    private bool _usageHistoryAvailable;
    private bool _refreshInProgress;
    private bool _themeControlsReady;
    private bool _windowReady;

    public MainWindow()
    {
        InitializeComponent();
        _settings = WidgetSettings.Load();

        Width = Math.Clamp(_settings.WindowWidth, MinWidth, 1800);
        Height = Math.Clamp(_settings.WindowHeight, MinHeight, 1400);
        Topmost = _settings.AlwaysOnTop;

        _client = new CodexAppServerClient(_settings.CodexPath);
        _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _refreshTimer.Tick += async (_, _) => await RefreshAsync();

        _settingsSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _settingsSaveTimer.Tick += (_, _) =>
        {
            _settingsSaveTimer.Stop();
            _settings.Save();
        };

        InitializeThemeControls();
        ApplyThemeBackground();
        ApplyTheme();
        UpdatePinButton();
        UpdateMaximizeButton();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        RestoreWindowPosition();
        _windowReady = true;
        ApplyTheme();
        _refreshTimer.Start();
        await RefreshAsync();
    }

    private void RestoreWindowPosition()
    {
        var hasSavedPosition = _settings.WindowLeft is { } left &&
                               _settings.WindowTop is { } top &&
                               IsVisibleOnVirtualDesktop(left, top, Width, Height);
        if (hasSavedPosition)
        {
            Left = _settings.WindowLeft!.Value;
            Top = _settings.WindowTop!.Value;
            return;
        }

        var workArea = SystemParameters.WorkArea;
        Left = Math.Max(workArea.Left + 16, workArea.Right - ActualWidth - 18);
        Top = Math.Max(workArea.Top + 16, workArea.Bottom - ActualHeight - 18);
    }

    private static bool IsVisibleOnVirtualDesktop(double left, double top, double width, double height)
    {
        const double visibleEdge = 72;
        return left + width >= SystemParameters.VirtualScreenLeft + visibleEdge &&
               left <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - visibleEdge &&
               top + height >= SystemParameters.VirtualScreenTop + visibleEdge &&
               top <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - visibleEdge;
    }

    private async Task RefreshAsync()
    {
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
            FooterStatusText.Text = string.IsNullOrWhiteSpace(snapshot.CodexVersion)
                ? $"更新于 {DateTime.Now:HH:mm:ss}"
                : $"{snapshot.CodexVersion} · {DateTime.Now:HH:mm:ss}";
            ChartFreshnessText.Text = $"截至 {DateTime.Now:HH:mm} · 每分钟更新";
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
        AccountPlanText.ToolTip = string.IsNullOrWhiteSpace(_client.ResolvedCodexPath)
            ? null
            : $"{_client.ResolvedCodexPath}\n来源：{_client.CodexSource}";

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

        _usageHistoryAvailable = snapshot.UsageHistoryAvailable;
        _dailyUsage = snapshot.DailyUsage;

        if (_usageHistoryAvailable)
        {
            LifetimeTokensText.Text = FormatTokens(snapshot.LifetimeTokens);

            var today = DateOnly.FromDateTime(DateTime.Today);
            var todayUsage = snapshot.DailyUsage.FirstOrDefault(item => item.Date == today);
            var latest = todayUsage ?? snapshot.DailyUsage.LastOrDefault();
            LatestDayLabel.Text = latest is null
                ? "最近一天"
                : latest.Date == today
                    ? $"今天 · {latest.Date:MM/dd}"
                    : $"最近一天 · {latest.Date:MM/dd}";
            LatestDayTokensText.Text = latest is null ? "0" : FormatTokens(latest.Tokens);

            var sevenDaysAgo = today.AddDays(-6);
            var weeklyTokens = snapshot.DailyUsage
                .Where(item => item.Date >= sevenDaysAgo && item.Date <= today)
                .Sum(item => item.Tokens);
            WeekTokensText.Text = FormatTokens(weeklyTokens);
        }
        else
        {
            LifetimeTokensText.Text = "—";
            LatestDayLabel.Text = "最近一天";
            LatestDayTokensText.Text = "—";
            WeekTokensText.Text = "—";
        }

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
        YAxisCanvas.Children.Clear();
        XAxisCanvas.Children.Clear();
        ChartHoverCard.Visibility = Visibility.Collapsed;

        var dailyDetailsAvailable = _usageHistoryAvailable && _dailyUsage.Count > 0;
        UsageUnavailableText.Visibility = dailyDetailsAvailable ? Visibility.Collapsed : Visibility.Visible;
        if (!dailyDetailsAvailable)
        {
            UsageUnavailableText.Text = _usageHistoryAvailable
                ? "Codex 暂未返回每日 Token 明细"
                : "当前 Codex 版本未提供历史 Token 数据";
            ChartPeakText.Text = "历史用量不可用";
            return;
        }

        if (UsageChart.ActualWidth <= 1 || UsageChart.ActualHeight <= 1) return;

        var today = DateOnly.FromDateTime(DateTime.Today);
        var firstDay = today.AddDays(-(ChartDayCount - 1));
        var values = Enumerable.Range(0, ChartDayCount)
            .Select(offset => firstDay.AddDays(offset))
            .Select(date => new DailyTokenUsage(
                date,
                _dailyUsage.FirstOrDefault(item => item.Date == date)?.Tokens ?? 0))
            .ToArray();

        var maximumValue = Math.Max(0, values.Max(item => item.Tokens));
        var axisMaximum = NiceAxisMaximum(maximumValue);
        var width = UsageChart.ActualWidth;
        var height = UsageChart.ActualHeight;
        const double topPadding = 7;
        const double bottomPadding = 4;
        var plotHeight = Math.Max(20, height - topPadding - bottomPadding);

        DrawYAxis(axisMaximum, width, height, topPadding, plotHeight);
        DrawXAxis(values, width, today);

        var slotWidth = width / values.Length;
        var barWidth = Math.Clamp(slotWidth * 0.56, 8, 34);
        var accent = (Brush)FindResource("AccentBrush");
        var muted = new SolidColorBrush(Color.FromArgb(150, 112, 126, 148));
        muted.Freeze();

        for (var index = 0; index < values.Length; index++)
        {
            var item = values[index];
            var isToday = item.Date == today;
            var proportionalHeight = item.Tokens <= 0
                ? 0
                : item.Tokens / (double)axisMaximum * plotHeight;
            var barHeight = item.Tokens <= 0
                ? (isToday ? 8 : 3)
                : Math.Max(isToday ? 9 : 5, proportionalHeight);
            var left = index * slotWidth + (slotWidth - barWidth) / 2;
            var top = topPadding + plotHeight - barHeight;

            var bar = new Rectangle
            {
                Width = barWidth,
                Height = barHeight,
                RadiusX = Math.Min(5, barWidth / 2),
                RadiusY = Math.Min(5, barWidth / 2),
                Fill = isToday ? accent : muted,
                Stroke = isToday ? (Brush)FindResource("TextBrush") : null,
                StrokeThickness = isToday ? 1 : 0,
                Opacity = isToday ? 1 : item.Tokens > 0 ? 0.76 : 0.34,
                IsHitTestVisible = false,
            };
            if (isToday)
            {
                bar.Effect = new DropShadowEffect
                {
                    Color = ((SolidColorBrush)accent).Color,
                    BlurRadius = 10,
                    ShadowDepth = 0,
                    Opacity = 0.42,
                };
            }
            Canvas.SetLeft(bar, left);
            Canvas.SetTop(bar, top);
            UsageChart.Children.Add(bar);

            var hitArea = new Rectangle
            {
                Width = slotWidth,
                Height = height,
                Fill = Brushes.Transparent,
                Cursor = Cursors.Hand,
            };
            hitArea.MouseEnter += (_, _) =>
            {
                bar.Opacity = 1;
                bar.Stroke = (Brush)FindResource("TextBrush");
                bar.StrokeThickness = 1;
                ShowChartHover(item, isToday);
            };
            hitArea.MouseLeave += (_, _) =>
            {
                bar.Opacity = isToday ? 1 : item.Tokens > 0 ? 0.76 : 0.34;
                bar.Stroke = isToday ? (Brush)FindResource("TextBrush") : null;
                bar.StrokeThickness = isToday ? 1 : 0;
                ChartHoverCard.Visibility = Visibility.Collapsed;
            };
            Canvas.SetLeft(hitArea, index * slotWidth);
            Canvas.SetTop(hitArea, 0);
            UsageChart.Children.Add(hitArea);
        }

        ChartPeakText.Text = $"峰值 {FormatTokens(maximumValue)} / 天";
    }

    private void ShowChartHover(DailyTokenUsage item, bool isToday)
    {
        ChartHoverTitleText.Text = isToday
            ? $"今天 · {item.Date:yyyy-MM-dd}"
            : item.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ChartHoverValueText.Text = $"{item.Tokens:N0} Token";
        ChartHoverNoteText.Text = isToday ? "每分钟从 Codex 重新读取" : "当日消耗";
        ChartHoverCard.Visibility = Visibility.Visible;
    }

    private void DrawYAxis(long axisMaximum, double plotWidth, double height, double topPadding, double plotHeight)
    {
        const int tickCount = 4;
        var gridBrush = new SolidColorBrush(Color.FromArgb(68, 145, 160, 181));
        gridBrush.Freeze();

        for (var tick = 0; tick <= tickCount; tick++)
        {
            var ratio = tick / (double)tickCount;
            var y = topPadding + plotHeight - ratio * plotHeight;
            var value = axisMaximum * ratio;

            var line = new Line
            {
                X1 = 0,
                X2 = plotWidth,
                Y1 = y,
                Y2 = y,
                Stroke = gridBrush,
                StrokeThickness = tick == 0 ? 1.1 : 0.8,
                StrokeDashArray = tick == 0 ? null : new DoubleCollection { 3, 4 },
                IsHitTestVisible = false,
            };
            UsageChart.Children.Add(line);

            var label = new TextBlock
            {
                Text = FormatAxisValue(value),
                Width = 44,
                TextAlignment = TextAlignment.Right,
                FontSize = 9.5,
                Foreground = (Brush)FindResource("MutedBrush"),
            };
            Canvas.SetLeft(label, 0);
            Canvas.SetTop(label, Math.Clamp(y - 7, 0, Math.Max(0, height - 15)));
            YAxisCanvas.Children.Add(label);
        }
    }

    private void DrawXAxis(IReadOnlyList<DailyTokenUsage> values, double width, DateOnly today)
    {
        var step = width >= 520 ? 2 : width >= 350 ? 3 : 4;
        var slotWidth = width / values.Count;
        for (var index = 0; index < values.Count; index++)
        {
            var item = values[index];
            var isToday = item.Date == today;
            if (index % step != 0 && !isToday) continue;

            var label = new TextBlock
            {
                Text = isToday ? "今天" : item.Date.ToString("M/d", CultureInfo.InvariantCulture),
                Width = 42,
                TextAlignment = TextAlignment.Center,
                FontSize = 9.5,
                FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = isToday ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("MutedBrush"),
            };
            Canvas.SetLeft(label, index * slotWidth + slotWidth / 2 - 21);
            Canvas.SetTop(label, 3);
            XAxisCanvas.Children.Add(label);
        }
    }

    private static long NiceAxisMaximum(long value)
    {
        if (value <= 0) return 1000;

        var exponent = Math.Floor(Math.Log10(value));
        var magnitude = Math.Pow(10, exponent);
        var fraction = value / magnitude;
        var niceFraction = fraction <= 1 ? 1 : fraction <= 2 ? 2 : fraction <= 5 ? 5 : 10;
        return Math.Max(1, (long)Math.Ceiling(niceFraction * magnitude));
    }

    private static string FormatAxisValue(double value)
    {
        if (value >= 1_000_000_000) return $"{value / 1_000_000_000:0.#}B";
        if (value >= 1_000_000) return $"{value / 1_000_000:0.#}M";
        if (value >= 1_000) return $"{value / 1_000:0.#}K";
        return value.ToString("0", CultureInfo.InvariantCulture);
    }

    private void InitializeThemeControls()
    {
        _themeControlsReady = false;
        if (!ThemePalettes.ContainsKey(_settings.ThemeName))
        {
            _settings.ThemeName = "deep-space";
        }
        _settings.GlassOpacity = Math.Clamp(_settings.GlassOpacity, 0, 1);
        _settings.BackgroundBlur = Math.Clamp(_settings.BackgroundBlur, 0, 32);
        OpacitySlider.Value = _settings.GlassOpacity * 100;
        BlurSlider.Value = _settings.BackgroundBlur;
        GlassEnabledCheckBox.IsChecked = _settings.GlassEnabled;
        _themeControlsReady = true;
        UpdateThemeControlLabels();
        UpdatePaletteButtonStates();
    }

    private void ApplyTheme()
    {
        var palette = ThemePalettes.TryGetValue(_settings.ThemeName, out var selected)
            ? selected
            : ThemePalettes["deep-space"];
        var hasImage = ThemeBackgroundImage.Source is not null;
        var opacity = Math.Clamp(_settings.GlassOpacity, 0, 1);

        SetThemeBrush("WindowBrush", WithAlpha(palette.Window, (byte)Math.Round(opacity * 242)));
        SetThemeBrush("CardBrush", WithAlpha(palette.Card, (byte)Math.Round(18 + opacity * 230)));
        SetThemeBrush("CardHoverBrush", WithAlpha(palette.CardHover, (byte)Math.Round(30 + opacity * 220)));
        SetThemeBrush("BorderBrush", WithAlpha(palette.Border, (byte)Math.Round(55 + opacity * 175)));
        SetThemeBrush("MutedBrush", palette.Muted);
        SetThemeBrush("AccentBrush", palette.Accent);
        SetThemeBrush("PurpleBrush", palette.Secondary);

        var tintAlpha = (byte)Math.Round(opacity * (hasImage ? 160 : 205));
        ThemeTintOverlay.Background = new SolidColorBrush(WithAlpha(palette.Window, tintAlpha));
        ThemeBackgroundBlurEffect.Radius = _settings.BackgroundBlur;
        ThemeAmbientBlurEffect.Radius = _settings.BackgroundBlur;
        ThemeBackgroundImage.Opacity = hasImage ? opacity * 0.95 : 0;
        ThemeAmbientLayer.Opacity = opacity * (hasImage ? 0.18 : 0.82);
        AmbientAccentBlob.Fill = new SolidColorBrush(WithAlpha(palette.Accent, 112));
        AmbientSecondaryBlob.Fill = new SolidColorBrush(WithAlpha(palette.Secondary, 92));
        WindowShell.BorderBrush = new SolidColorBrush(WithAlpha(palette.Border, (byte)Math.Round(70 + opacity * 120)));

        GlassEffectService.Apply(this, _settings.GlassEnabled && opacity > 0.01, palette.Window, opacity);
        UpdateThemeControlLabels();
        UpdatePaletteButtonStates();
        DrawUsageChart();
    }

    private void ApplyThemeBackground()
    {
        ThemeBackgroundImage.Source = null;
        var path = _settings.ThemeBackgroundPath;
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            BackgroundImageNameText.Text = "未选择图片";
            return;
        }

        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 1920;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            ThemeBackgroundImage.Source = bitmap;
            BackgroundImageNameText.Text = System.IO.Path.GetFileName(path);
        }
        catch
        {
            BackgroundImageNameText.Text = "图片无法读取，请重新选择";
        }
    }

    private void SetThemeBrush(string resourceKey, Color color)
    {
        var brush = new SolidColorBrush(color);
        Application.Current.Resources[resourceKey] = brush;
    }

    private static Color WithAlpha(Color color, byte alpha)
        => Color.FromArgb(alpha, color.R, color.G, color.B);

    private static Color Hex(string value)
        => (Color)ColorConverter.ConvertFromString(value);

    private void UpdateThemeControlLabels()
    {
        if (OpacityValueText is null || BlurValueText is null) return;
        OpacityValueText.Text = $"{_settings.GlassOpacity * 100:0}%";
        BlurValueText.Text = $"{_settings.BackgroundBlur:0} px";
    }

    private void UpdatePaletteButtonStates()
    {
        if (ThemePalettePanel is null) return;
        foreach (var button in ThemePalettePanel.Children.OfType<Button>())
        {
            var selected = string.Equals(button.Tag as string, _settings.ThemeName, StringComparison.OrdinalIgnoreCase);
            button.Opacity = selected ? 1 : 0.62;
            button.FontWeight = selected ? FontWeights.Bold : FontWeights.SemiBold;
        }
    }

    private void QueueSettingsSave()
    {
        if (!_windowReady) return;
        _settingsSaveTimer.Stop();
        _settingsSaveTimer.Start();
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
        if (message.Contains("method not found", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("unknown variant", StringComparison.OrdinalIgnoreCase) ||
            message.Contains("not initialized", StringComparison.OrdinalIgnoreCase))
            return "当前 Codex 版本与用量接口不兼容。请先更新 Codex，再点击刷新。";
        return message.Length > 360 ? message[..360] + "…" : message;
    }

    private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshAsync();

    private async void ChooseCodexButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 Codex CLI",
            Filter = "Codex CLI (codex.exe)|codex.exe|可执行文件 (*.exe)|*.exe",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != true) return;

        _settings.CodexPath = dialog.FileName;
        _settings.Save();
        await _client.DisposeAsync();
        _client = new CodexAppServerClient(_settings.CodexPath);
        await RefreshAsync();
    }

    private void OpenThemeButton_Click(object sender, RoutedEventArgs e)
    {
        ThemeOverlay.Visibility = Visibility.Visible;
        UpdateThemeControlLabels();
        UpdatePaletteButtonStates();
    }

    private void CloseThemeButton_Click(object sender, RoutedEventArgs e)
        => ThemeOverlay.Visibility = Visibility.Collapsed;

    private void PaletteButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string themeName } || !ThemePalettes.ContainsKey(themeName)) return;
        _settings.ThemeName = themeName;
        ApplyTheme();
        QueueSettingsSave();
    }

    private void ThemeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_themeControlsReady) return;
        _settings.GlassOpacity = Math.Clamp(OpacitySlider.Value / 100, 0, 1);
        _settings.BackgroundBlur = Math.Clamp(BlurSlider.Value, 0, 32);
        ApplyTheme();
        QueueSettingsSave();
    }

    private void GlassEnabledCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!_themeControlsReady) return;
        _settings.GlassEnabled = GlassEnabledCheckBox.IsChecked == true;
        ApplyTheme();
        QueueSettingsSave();
    }

    private void ChooseThemeBackgroundButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择 DIY 主题背景",
            Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            _settings.ThemeBackgroundPath = WidgetSettings.ImportThemeBackground(dialog.FileName);
            ApplyThemeBackground();
            ApplyTheme();
            _settings.Save();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.GetBaseException().Message, "无法使用这张图片", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ClearThemeBackgroundButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            WidgetSettings.DeleteThemeBackground();
        }
        catch
        {
            // The visual state can still be cleared if the cached file is locked.
        }
        _settings.ThemeBackgroundPath = null;
        ApplyThemeBackground();
        ApplyTheme();
        _settings.Save();
    }

    private void ResetThemeButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.ThemeName = "deep-space";
        _settings.GlassOpacity = 0.82;
        _settings.BackgroundBlur = 16;
        _settings.GlassEnabled = true;
        _settings.ThemeBackgroundPath = null;
        try
        {
            WidgetSettings.DeleteThemeBackground();
        }
        catch
        {
        }

        InitializeThemeControls();
        ApplyThemeBackground();
        ApplyTheme();
        _settings.Save();
    }

    private void OpenCodexDocsButton_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl("https://developers.openai.com/codex/", "Codex 文档");

    private void OpenGitHubProfileButton_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(DeveloperProfileUrl, "九应的 GitHub 主页");

    private void OpenExternalUrl(string url, string description)
    {
        try
        {
            Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"无法打开浏览器：{ex.Message}\n\n请手动访问{description}：\n{url}",
                "Codex Usage Widget",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        _settings.AlwaysOnTop = Topmost;
        _settings.Save();
        UpdatePinButton();
    }

    private void UpdatePinButton()
    {
        if (PinButton is null) return;
        PinButton.Opacity = Topmost ? 1 : 0.48;
        PinButton.ToolTip = Topmost ? "取消置顶" : "保持置顶";
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeButton_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ToggleMaximize()
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void UpdateMaximizeButton()
    {
        if (MaximizeButton is null) return;
        var maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "❐" : "□";
        MaximizeButton.ToolTip = maximized ? "还原" : "最大化";
        WindowShell.Margin = new Thickness(0);
        WindowShell.CornerRadius = maximized ? new CornerRadius(0) : new CornerRadius(20);
    }

    private void TitleBar_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;

        var source = e.OriginalSource as DependencyObject;
        while (source is not null)
        {
            if (source is Button) return;
            source = VisualTreeHelper.GetParent(source);
        }

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            e.Handled = true;
            return;
        }

        if (WindowState == WindowState.Normal)
        {
            DragMove();
            e.Handled = true;
        }
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (WindowState != WindowState.Normal || sender is not Thumb { Tag: string edge }) return;

        var currentWidth = ActualWidth;
        var currentHeight = ActualHeight;
        if (edge.Contains("Left", StringComparison.Ordinal))
        {
            var newWidth = Math.Max(MinWidth, currentWidth - e.HorizontalChange);
            Left += currentWidth - newWidth;
            Width = newWidth;
        }
        if (edge.Contains("Right", StringComparison.Ordinal))
        {
            Width = Math.Max(MinWidth, currentWidth + e.HorizontalChange);
        }
        if (edge.Contains("Top", StringComparison.Ordinal))
        {
            var newHeight = Math.Max(MinHeight, currentHeight - e.VerticalChange);
            Top += currentHeight - newHeight;
            Height = newHeight;
        }
        if (edge.Contains("Bottom", StringComparison.Ordinal))
        {
            Height = Math.Max(MinHeight, currentHeight + e.VerticalChange);
        }
    }

    private void UsageChart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawUsageChart();

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_windowReady || WindowState != WindowState.Normal) return;
        _settings.WindowWidth = ActualWidth;
        _settings.WindowHeight = ActualHeight;
        QueueSettingsSave();
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (!_windowReady || WindowState != WindowState.Normal) return;
        _settings.WindowLeft = Left;
        _settings.WindowTop = Top;
        QueueSettingsSave();
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        UpdateMaximizeButton();
        Dispatcher.BeginInvoke(DrawUsageChart, DispatcherPriority.Loaded);
    }

    private async void Window_Closed(object? sender, EventArgs e)
    {
        _refreshTimer.Stop();
        _settingsSaveTimer.Stop();
        if (WindowState == WindowState.Normal)
        {
            _settings.WindowWidth = ActualWidth;
            _settings.WindowHeight = ActualHeight;
            _settings.WindowLeft = Left;
            _settings.WindowTop = Top;
        }
        _settings.Save();
        await _client.DisposeAsync();
    }
}
