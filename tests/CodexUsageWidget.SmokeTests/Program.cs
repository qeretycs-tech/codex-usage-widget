using CodexUsageWidget.Services;

await using var client = new CodexAppServerClient(configuredCodexPath: null);

try
{
    var snapshot = await client.FetchUsageAsync();
    if (snapshot.PrimaryQuota is null && snapshot.SecondaryQuota is null)
    {
        Console.Error.WriteLine("FAILED: Codex returned no quota windows.");
        return 2;
    }

    Console.WriteLine("OK: Codex app-server connection and quota parsing succeeded.");
    Console.WriteLine($"Plan: {snapshot.AccountPlan}");
    Console.WriteLine($"Daily usage buckets: {snapshot.DailyUsage.Count}");
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"FAILED: {ex.GetBaseException().Message}");
    return 1;
}
