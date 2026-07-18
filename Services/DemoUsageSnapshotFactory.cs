using CodexUsageWidget.Models;

namespace CodexUsageWidget.Services;

public static class DemoUsageSnapshotFactory
{
    public static UsageSnapshot? CreateIfRequested()
    {
        if (!Environment.GetCommandLineArgs().Any(argument =>
                argument.Equals("--demo", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var dailyTokens = new long[]
        {
            18_000_000, 24_000_000, 21_000_000, 56_000_000, 49_000_000,
            43_000_000, 192_000_000, 128_000_000, 421_000_000, 386_000_000,
            612_000_000, 548_000_000, 497_000_000, 72_000_000,
        };
        var usage = dailyTokens
            .Select((tokens, index) => new DailyTokenUsage(today.AddDays(index - 13), tokens))
            .ToArray();

        return new UsageSnapshot(
            "Codex Pro 5×",
            new QuotaWindow(24, 10_080, DateTimeOffset.Now.AddDays(6).AddHours(5)),
            null,
            4,
            3_860_000_000,
            dailyTokens.Max(),
            8,
            usage);
    }
}
