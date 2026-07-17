namespace CodexUsageWidget.Models;

public sealed record QuotaWindow(
    double UsedPercent,
    int WindowDurationMins,
    DateTimeOffset? ResetsAt);

public sealed record DailyTokenUsage(
    DateOnly Date,
    long Tokens);

public sealed record UsageSnapshot(
    string AccountPlan,
    string? CodexVersion,
    QuotaWindow? PrimaryQuota,
    QuotaWindow? SecondaryQuota,
    int AvailableResetCredits,
    long LifetimeTokens,
    long PeakDailyTokens,
    int CurrentStreakDays,
    bool UsageHistoryAvailable,
    IReadOnlyList<DailyTokenUsage> DailyUsage);
