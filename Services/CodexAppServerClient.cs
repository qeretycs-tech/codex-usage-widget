using System.Collections.Concurrent;
using System.Diagnostics;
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

    public CodexAppServerClient(string? configuredCodexPath)
    {
        _configuredCodexPath = configuredCodexPath;
    }

    public async Task<UsageSnapshot> FetchUsageAsync(CancellationToken cancellationToken = default)
    {
        await EnsureStartedAsync(cancellationToken);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(25));

        var accountTask = RequestAsync("account/read", new { refreshToken = false }, timeoutCts.Token);
        var limitsTask = RequestAsync("account/rateLimits/read", null, timeoutCts.Token);
        var usageTask = RequestAsync("account/usage/read", null, timeoutCts.Token);

        await Task.WhenAll(accountTask, limitsTask, usageTask);
        return ParseSnapshot(accountTask.Result, limitsTask.Result, usageTask.Result);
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

        var executable = ResolveCodexExecutable();
        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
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
            throw new InvalidOperationException($"无法启动 Codex CLI（{ex.Message}）。请点击“设置路径”选择 codex.exe。", ex);
        }

        _readTask = ReadLoopAsync(_process.StandardOutput, _lifetimeCts.Token);
        _errorTask = ErrorLoopAsync(_process.StandardError, _lifetimeCts.Token);

        try
        {
            await RequestAsync("initialize", new
            {
                clientInfo = new
                {
                    name = "codex-usage-widget",
                    title = "Codex Usage Widget",
                    version = typeof(CodexAppServerClient).Assembly.GetName().Version?.ToString(3) ?? "1.8.0",
                },
                capabilities = new { },
            }, cancellationToken);
            await SendNotificationAsync("initialized", cancellationToken);
            _initialized = true;
        }
        catch (Exception ex)
        {
            var details = GetRecentErrors();
            await StopAsync();
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(details) ? ex.Message : $"{ex.Message}\n{details}", ex);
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

    private static UsageSnapshot ParseSnapshot(JsonElement account, JsonElement limits, JsonElement usage)
    {
        var accountPlan = "ChatGPT";
        if (account.TryGetProperty("account", out var accountInfo) && accountInfo.ValueKind == JsonValueKind.Object)
        {
            accountPlan = GetString(accountInfo, "planType") switch
            {
                "plus" => "ChatGPT Plus",
                "pro" => "ChatGPT Pro",
                "team" => "ChatGPT Team",
                "business" => "ChatGPT Business",
                "enterprise" => "ChatGPT Enterprise",
                { Length: > 0 } raw => $"ChatGPT {char.ToUpperInvariant(raw[0])}{raw[1..]}",
                _ => "ChatGPT",
            };
        }

        JsonElement rateLimits = default;
        if (!limits.TryGetProperty("rateLimits", out rateLimits) || rateLimits.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Codex 没有返回可用的额度数据。请确认当前使用 ChatGPT 账号登录。 ");
        }

        accountPlan = GetString(rateLimits, "planType") switch
        {
            "prolite" or "pro5x" => "Codex Pro 5×",
            "proheavy" or "pro20x" => "Codex Pro 20×",
            "pro" => "ChatGPT Pro",
            "plus" => "ChatGPT Plus",
            _ => accountPlan,
        };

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
        if (usage.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.Object)
        {
            lifetimeTokens = GetInt64(summary, "lifetimeTokens");
            peakDailyTokens = GetInt64(summary, "peakDailyTokens");
            streak = GetInt32(summary, "currentStreakDays");
        }

        var buckets = new List<DailyTokenUsage>();
        if (usage.TryGetProperty("dailyUsageBuckets", out var dailyUsage) && dailyUsage.ValueKind == JsonValueKind.Array)
        {
            foreach (var bucket in dailyUsage.EnumerateArray())
            {
                var dateText = GetString(bucket, "startDate");
                if (DateOnly.TryParse(dateText, out var date))
                {
                    buckets.Add(new DailyTokenUsage(date, GetInt64(bucket, "tokens")));
                }
            }
        }

        return new UsageSnapshot(
            accountPlan,
            primary,
            secondary,
            resetCredits,
            lifetimeTokens,
            peakDailyTokens,
            streak,
            buckets.OrderBy(item => item.Date).ToArray());
    }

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

    private string ResolveCodexExecutable()
    {
        if (!string.IsNullOrWhiteSpace(_configuredCodexPath) && File.Exists(_configuredCodexPath))
        {
            return _configuredCodexPath;
        }

        var environmentPath = Environment.GetEnvironmentVariable("CODEX_PATH");
        if (!string.IsNullOrWhiteSpace(environmentPath) && File.Exists(environmentPath))
        {
            return environmentPath;
        }

        var localCandidate = Path.Combine(AppContext.BaseDirectory, "codex.exe");
        if (File.Exists(localCandidate))
        {
            return localCandidate;
        }

        var aliasCandidate = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "WindowsApps", "codex.exe");
        if (File.Exists(aliasCandidate))
        {
            return aliasCandidate;
        }

        try
        {
            var windowsApps = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
            if (Directory.Exists(windowsApps))
            {
                var packageCandidate = Directory.EnumerateDirectories(windowsApps, "OpenAI.Codex_*_x64__2p2nqsd0c76g0")
                    .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
                    .Select(path => Path.Combine(path, "app", "resources", "codex.exe"))
                    .FirstOrDefault(File.Exists);
                if (packageCandidate is not null)
                {
                    return packageCandidate;
                }
            }
        }
        catch
        {
            // WindowsApps may not permit directory enumeration; PATH is the final fallback.
        }

        return "codex.exe";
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
