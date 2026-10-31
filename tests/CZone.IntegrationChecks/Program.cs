using CZone.IntegrationChecks;

try
{
    if (args.Contains("--milestone3"))
    {
        using var checkout = new Milestone3Checks();
        await checkout.RunAsync(args.Contains("--browser-only"));
        Console.WriteLine(args.Contains("--browser-only")
            ? "PASS milestone 3 browser/rules subset; full SQL/restart suite was not selected."
            : "PASS milestone 3 checkout checks. Full business reporting and operational proof remain later milestones.");
        return 0;
    }
    using var suite = new Milestone2Checks();
    await suite.RunAsync();
    Console.WriteLine("PASS milestone 2 accounts/catalog regression. Run milestone 3 separately for checkout; full operational proof remains pending.");
    return 0;
}
catch (Exception exception)
{
    // Assertions contain labels/statuses only; never dump a request/response body with credentials or tokens.
    Console.Error.WriteLine("FAIL " + exception.Message);
    return 1;
}
