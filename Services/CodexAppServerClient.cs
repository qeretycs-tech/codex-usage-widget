using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using CodexUsageWidget.Models;

namespace CodexUsageWidget.Services;

public sealed class CodexAppServerClient : IAsyncDisposable
{
    private readonly string? _configuredCodexPath;
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly StringBuilder _recentErrors = new();
    private Process? _process;
    private CancellationTokenSource? _lifetimeCts;
    private Task? _readTask;
    private Task? _errorTask;
    private long _nextId;
    private bool _initialized;
    private string? _codexVersion;

    public CodexAppServerClient(string? configuredCodexPath)
    {
        _configuredCodexPath = configuredCodexPath;
    }

    public string? ResolvedCodexPath { get; private set; }
    public string? CodexSource { get; private set; }

    public async Task<UsageSnapshot> FetchUsageAsync(CancellationToken cancellationToken = default)
    {
        await EnsureStartedAsync(cancellationToken);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));

        var accountTask = RequestAsync("account/read", new { refreshToken = false }, timeoutCts.Token);
        var limitsTask = RequestAsync("account/rateLimits/read", null, timeoutCts.Token);
        var usageTask = TryRequestAsync("account/usage/read", null, timeoutCts.Token);

        await Task.WhenAll(accountTask, limitsTask);
        var usage = await usageTask;
        return ParseSnapshot(accountTask.Result, limitsTask.Result, usage, _codexVersion);
    }

    private async Task EnsureStartedAsync(CancellationToken cancellationToken)
    {
        if (_process is { HasExited: false } && _initialized)
        {
            return;
        }

        await StopAsync();
        _recentErrors.Clear();
        _initialized = false;
        _lifetimeCts = new CancellationTokenSource();

        var installation = CodexLocator.Resolve(_configuredCodexPath);
        ResolvedCodexPath = installation.ExecutablePath;
        CodexSource = installation.Source;
        _codexVersion = await CodexLocator.ReadVersionAsync(installation.ExecutablePath, cancellationToken);

        var startInfo = new ProcessStartInfo
        {
            FileName = installation.ExecutablePath,
            Arguments = "app-server --stdio",
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };

        var codexHome = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
        if (Directory.Exists(codexHome))
        {
            startInfo.Environment["CODEX_HOME"] = codexHome;
        }

        try
        {
            _process = Process.Start(startInfo) ?? throw new InvalidOperationException("Codex 进程未能启动。");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"无法启动 Codex CLI（{ex.Message}）。请点击“设置路径”选择 codex.exe。",
                ex);
        }

        _readTask = ReadLoopAsync(_process.StandardOutput, _lifetimeCts.Token);
        _errorTask = ErrorLoopAsync(_process.StandardError, _lifetimeCts.Token);

        try
        {
            await RequestAsync("initialize", new
            {
                clientInfo = new
                {
                    name = "codex_usage_widget",
                    title = "Codex Usage Widget",
                    version = "1.0.0",
                },
            }, cancellationToken);
            await SendNotificationAsync("initialized", cancellationToken);
            _initialized = true;
        }
        catch (Exception ex)
        {
            var details = GetRecentErrors();
            await StopAsync();
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(details) ? ex.Message : $"{ex.Message}\n{details}",
                ex);
        }
    }

    private async Task<JsonElement?> TryRequestAsync(
        string method,
        object? parameters,
        CancellationToken cancellationToken)
    {
        try
        {
            return await RequestAsync(method, parameters, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private async Task<JsonElement> RequestAsync(string method, object? parameters, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _nextId);
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = completion;

        try
        {
            var payload = parameters is null
                ? JsonSerializer.Serialize(new { method, id })
                : JsonSerializer.Serialize(new { method, id, @params = parameters });
            await WriteLineAsync(payload, cancellationToken);

            using var registration = cancellationToken.Register(() => completion.TrySetCanceled(cancellationToken));
            return await completion.Task.ConfigureAwait(false);
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    private Task SendNotificationAsync(string method, CancellationToken cancellationToken)
        => WriteLineAsync(JsonSerializer.Serialize(new { method }), cancellationToken);

    private async Task WriteLineAsync(string line, CancellationToken cancellationToken)
    {
        var process = _process;
        if (process is null || process.HasExited)
        {
            throw new InvalidOperationException("Codex app-server 未运行。");
        }

        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await process.StandardInput.WriteLineAsync(line.AsMemory(), cancellationToken);
            await process.StandardInput.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async Task ReadLoopAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                if (line is null)
                {
                    break;
                }

                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (!root.TryGetProperty("id", out var idElement) || !idElement.TryGetInt64(out var id))
                {
                    continue;
                }

                if (!_pending.TryGetValue(id, out var completion))
                {
                    continue;
                }

                if (root.TryGetProperty("error", out var error))
                {
                    var message = error.TryGetProperty("message", out var messageElement)
                        ? messageElement.GetString()
                        : error.GetRawText();
                    completion.TrySetException(new InvalidOperationException(message ?? "Codex 返回了未知错误。"));
                }
                else if (root.TryGetProperty("result", out var result))
                {
                    completion.TrySetResult(result.Clone());
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            FailAllPending(ex);
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                FailAllPending(new InvalidOperationException($"Codex app-server 已停止。{GetRecentErrors()}"));
            }
        }
    }

    private async Task ErrorLoopAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken);
                if (line is null)
                {
                    break;
                }

                lock (_recentErrors)
                {
                    if (_recentErrors.Length > 1600)
                    {
                        _recentErrors.Remove(0, Math.Min(800, _recentErrors.Length));
                    }
                    _recentErrors.AppendLine(line);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private static UsageSnapshot ParseSnapshot(
        JsonElement account,
        JsonElement limits,
        JsonElement? usage,
        string? codexVersion)
    {
        var accountPlan = "ChatGPT";
        if (account.TryGetProperty("account", out var accountInfo) && accountInfo.ValueKind == JsonValueKind.Object)
        {
            accountPlan = FormatPlan(GetString(accountInfo, "planType"));
        }

        if (!TryGetRateLimits(limits, out var rateLimits))
        {
            throw new InvalidOperationException(
                "Codex 没有返回可用的额度数据。请确认已使用 ChatGPT 账号登录，并将 Codex 更新到最新版。");
        }

        var rateLimitPlan = GetString(rateLimits, "planType");
        if (!string.IsNullOrWhiteSpace(rateLimitPlan))
        {
            accountPlan = FormatPlan(rateLimitPlan);
        }

        var primary = ParseQuota(rateLimits, "primary");
        var secondary = ParseQuota(rateLimits, "secondary");
        var resetCredits = 0;
        if (limits.TryGetProperty("rateLimitResetCredits", out var credits) && credits.ValueKind == JsonValueKind.Object)
        {
            resetCredits = GetInt32(credits, "availableCount");
        }

        long lifetimeTokens = 0;
        long peakDailyTokens = 0;
        var streak = 0;
        var buckets = new List<DailyTokenUsage>();
        var usageHistoryAvailable = usage is { ValueKind: JsonValueKind.Object };

        if (usage is { } usageValue)
        {
            if (usageValue.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.Object)
            {
                lifetimeTokens = GetInt64(summary, "lifetimeTokens");
                peakDailyTokens = GetInt64(summary, "peakDailyTokens");
                streak = GetInt32(summary, "currentStreakDays");
            }

            if (usageValue.TryGetProperty("dailyUsageBuckets", out var dailyUsage) && dailyUsage.ValueKind == JsonValueKind.Array)
            {
                foreach (var bucket in dailyUsage.EnumerateArray())
                {
                    var dateText = GetString(bucket, "startDate");
                    if (TryParseUsageDate(dateText, out var date))
                    {
                        buckets.Add(new DailyTokenUsage(date, GetInt64(bucket, "tokens")));
                    }
                }
            }
        }

        return new UsageSnapshot(
            accountPlan,
            codexVersion,
            primary,
            secondary,
            resetCredits,
            lifetimeTokens,
            peakDailyTokens,
            streak,
            usageHistoryAvailable,
            buckets
                .GroupBy(item => item.Date)
                .Select(group => new DailyTokenUsage(group.Key, group.Sum(item => item.Tokens)))
                .OrderBy(item => item.Date)
                .ToArray());
    }

    private static bool TryParseUsageDate(string text, out DateOnly date)
    {
        if (DateOnly.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out date))
        {
            return true;
        }

        if (DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
                out var dateTime))
        {
            date = DateOnly.FromDateTime(dateTime.LocalDateTime);
            return true;
        }

        date = default;
        return false;
    }

    private static bool TryGetRateLimits(JsonElement limits, out JsonElement rateLimits)
    {
        if (limits.TryGetProperty("rateLimits", out rateLimits) && rateLimits.ValueKind == JsonValueKind.Object)
        {
            return true;
        }

        if (limits.TryGetProperty("rateLimitsByLimitId", out var byId) && byId.ValueKind == JsonValueKind.Object)
        {
            if (byId.TryGetProperty("codex", out rateLimits) && rateLimits.ValueKind == JsonValueKind.Object)
            {
                return true;
            }

            foreach (var property in byId.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    rateLimits = property.Value;
                    return true;
                }
            }
        }

        rateLimits = default;
        return false;
    }

    private static string FormatPlan(string raw)
        => raw switch
        {
            "free" => "ChatGPT Free",
            "go" => "ChatGPT Go",
            "plus" => "ChatGPT Plus",
            "pro" => "ChatGPT Pro",
            "prolite" => "Codex Pro 5×",
            "proheavy" => "Codex Pro 20×",
            "team" => "ChatGPT Team",
            "business" or "self_serve_business_usage_based" => "ChatGPT Business",
            "enterprise" or "enterprise_cbp_usage_based" => "ChatGPT Enterprise",
            "edu" => "ChatGPT Edu",
            { Length: > 0 } => $"ChatGPT {raw}",
            _ => "ChatGPT",
        };

    private static QuotaWindow? ParseQuota(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var quota) || quota.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var used = GetDouble(quota, "usedPercent");
        var duration = GetInt32(quota, "windowDurationMins");
        DateTimeOffset? reset = null;
        var resetSeconds = GetInt64(quota, "resetsAt");
        if (resetSeconds > 0)
        {
            reset = DateTimeOffset.FromUnixTimeSeconds(resetSeconds).ToLocalTime();
        }

        return new QuotaWindow(Math.Clamp(used, 0, 100), duration, reset);
    }

    private static string GetString(JsonElement parent, string name)
        => parent.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? string.Empty
            : string.Empty;

    private static long GetInt64(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)) return number;
        return value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out number) ? number : 0;
    }

    private static int GetInt32(JsonElement parent, string name)
        => (int)Math.Clamp(GetInt64(parent, name), int.MinValue, int.MaxValue);

    private static double GetDouble(JsonElement parent, string name)
    {
        if (!parent.TryGetProperty(name, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)) return number;
        return value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), out number) ? number : 0;
    }

    private string GetRecentErrors()
    {
        lock (_recentErrors)
        {
            return _recentErrors.ToString().Trim();
        }
    }

    private void FailAllPending(Exception exception)
    {
        foreach (var pair in _pending)
        {
            pair.Value.TrySetException(exception);
        }
    }

    private async Task StopAsync()
    {
        _initialized = false;
        _lifetimeCts?.Cancel();

        if (_process is not null)
        {
            try
            {
                _process.StandardInput.Close();
                if (!_process.HasExited)
                {
                    _process.Kill(entireProcessTree: true);
                    await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2));
                }
            }
            catch
            {
            }
            finally
            {
                _process.Dispose();
                _process = null;
            }
        }

        _lifetimeCts?.Dispose();
        _lifetimeCts = null;
        _readTask = null;
        _errorTask = null;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _writeLock.Dispose();
    }
}
