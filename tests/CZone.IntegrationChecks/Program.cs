using CZone.IntegrationChecks;

try
{
    using var suite = new Milestone2Checks();
    await suite.RunAsync();
    Console.WriteLine("PASS milestone 2 integration checks. Checkout/reservation/recovery and full monitoring remain later milestones.");
    return 0;
}
catch (Exception exception)
{
    // Assertions contain labels/statuses only; never dump a request/response body with credentials or tokens.
    Console.Error.WriteLine("FAIL " + exception.Message);
    return 1;
}
