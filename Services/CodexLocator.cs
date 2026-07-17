using System.Diagnostics;
using System.IO;

namespace CodexUsageWidget.Services;

public sealed record CodexInstallation(string ExecutablePath, string Source);

public static class CodexLocator
{
    public static CodexInstallation Resolve(string? configuredPath)
    {
        foreach (var candidate in EnumerateCandidates(configuredPath))
        {
            if (File.Exists(candidate.Path))
            {
                return new CodexInstallation(Path.GetFullPath(candidate.Path), candidate.Source);
            }
        }

        throw new FileNotFoundException(
            "没有找到 Codex CLI。请先安装或更新 Codex，然后点击“设置路径”选择 codex.exe。");
    }

    public static async Task<string?> ReadVersionAsync(
        string executablePath,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            Arguments = "--version",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return null;
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

        try
        {
            var standardOutput = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
            var standardError = process.StandardError.ReadToEndAsync(timeoutCts.Token);
            await process.WaitForExitAsync(timeoutCts.Token);
            var text = string.Join(" ", await standardOutput, await standardError).Trim();
            return string.IsNullOrWhiteSpace(text) ? null : text;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
            }

            return null;
        }
    }

    private static IEnumerable<(string Path, string Source)> EnumerateCandidates(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath))
        {
            yield return (configuredPath, "用户设置");
        }

        var environmentPath = Environment.GetEnvironmentVariable("CODEX_PATH");
        if (!string.IsNullOrWhiteSpace(environmentPath))
        {
            yield return (environmentPath, "CODEX_PATH");
        }

        var localCandidate = Path.Combine(AppContext.BaseDirectory, "codex.exe");
        yield return (localCandidate, "应用目录");

        var pathValue = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string fullPath;
            try
            {
                fullPath = Path.Combine(directory.Trim('"'), "codex.exe");
            }
            catch
            {
                continue;
            }

            yield return (fullPath, "PATH");
        }

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            yield return (
                Path.Combine(localAppData, "Microsoft", "WindowsApps", "codex.exe"),
                "Windows 应用执行别名");
        }

        foreach (var candidate in EnumerateMicrosoftStoreCandidates())
        {
            yield return candidate;
        }
    }

    private static IEnumerable<(string Path, string Source)> EnumerateMicrosoftStoreCandidates()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (string.IsNullOrWhiteSpace(programFiles))
        {
            yield break;
        }

        var windowsApps = Path.Combine(programFiles, "WindowsApps");
        if (!Directory.Exists(windowsApps))
        {
            yield break;
        }

        IEnumerable<string> packages;
        try
        {
            packages = Directory.EnumerateDirectories(windowsApps, "OpenAI.Codex_*_x64__2p2nqsd0c76g0")
                .Concat(Directory.EnumerateDirectories(windowsApps, "OpenAI.Codex_*_arm64__2p2nqsd0c76g0"))
                .OrderByDescending(path => path, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
        catch
        {
            yield break;
        }

        foreach (var package in packages)
        {
            yield return (
                Path.Combine(package, "app", "resources", "codex.exe"),
                "Microsoft Store Codex");
        }
    }
}
