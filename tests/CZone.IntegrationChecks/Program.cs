using CZone.IntegrationChecks;

try
{
    if (args.Contains("--ui-redesign"))
    {
        using var check = new CheckSupport();
        var output = Path.GetFullPath(Path.Combine(".local", "redesign-browser", Guid.NewGuid().ToString("N")));
        await BrowserChecks.RunAsync(check.Identity, output, Guid.Empty, redesign: true);
        Console.WriteLine("Screenshots: " + output);
        return 0;
    }
    if (args.Contains("--api-reference"))
    {
        await ApiReferenceChecks.RunAsync();
        return 0;
    }
    if (args.Contains("--portable-keys"))
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Portable key reprotection proof requires Windows.");
        await PortableKeyChecks.RunAsync();
        return 0;
    }
    if (args.Contains("--setup-repeat"))
    {
        using var setup = new Milestone3Checks();
        await setup.RunSetupRepeatAsync();
        return 0;
    }
    if (args.Contains("--recovery-snapshot") || args.Contains("--recovery-runtime"))
    {
        using var recovery = new Milestone3Checks();
        await recovery.RunRecoverySnapshotAsync(args.Contains("--recovery-runtime"));
        return 0;
    }
    if (args.Contains("--verify-reference-cleanup"))
    {
        using var benchmark = new Milestone3Checks();
        await benchmark.VerifyReferenceCleanupAsync();
        return 0;
    }
    if (args.Contains("--reference-benchmark"))
    {
        using var benchmark = new Milestone3Checks();
        await benchmark.RunReferenceBenchmarkAsync();
        return 0;
    }
    if (args.Contains("--sustained-alerts"))
    {
        await SustainedAlertChecks.RunAsync();
        return 0;
    }
    if (args.Contains("--recovery-tracing"))
    {
        using var recovery = new Milestone3Checks();
        await recovery.RunRecoveryTraceAsync();
        return 0;
    }
    if (args.Contains("--usability"))
    {
        using var usability = new Milestone3Checks();
        await usability.RunPart4Async(reports: true, usability: true);
        return 0;
    }
    if (args.Contains("--catalog-forms"))
    {
        await CatalogFormChecks.RunAsync();
        await CatalogDeletionChecks.RunAsync();
        return 0;
    }
    if (args.Contains("--operations-live"))
    {
        using var operations = new Milestone3Checks();
        await operations.RunLiveOperationsAsync();
        Console.WriteLine("PASS selected live operational checks; see the evidence file for scope. Full milestone 5 remains pending.");
        return 0;
    }
    if (args.Contains("--operations-unit"))
    {
        await OperationsChecks.RunAsync();
        return 0;
    }
    if (args.Contains("--milestone4-part1") || args.Contains("--milestone4"))
    {
        using var business = new Milestone3Checks();
        await business.RunPart4Async(args.Contains("--milestone4"));
        Console.WriteLine(args.Contains("--milestone4")?"PASS milestone 4 business/report/export/audit checks.":"PASS milestone 4 first-half checks. Reports, CSV exports and audit views are not included.");
        return 0;
    }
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
    var frame = new System.Diagnostics.StackTrace(exception, true).GetFrames()
        .FirstOrDefault(item => item.GetMethod()?.DeclaringType?.Namespace == "CZone.IntegrationChecks" && item.GetFileLineNumber() > 0);
    if (frame is not null) Console.Error.WriteLine("Check location: " + Path.GetFileName(frame.GetFileName()) + ":" + frame.GetFileLineNumber());
    return 1;
}
