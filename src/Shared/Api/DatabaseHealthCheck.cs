using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace CZone.Hosting;

public sealed class DatabaseHealthCheck<TContext>(IServiceScopeFactory scopeFactory) : IHealthCheck where TContext : DbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<TContext>();
            var table = database.Model.GetEntityTypes().First(entity => entity.GetTableName() is not null);
            // Identifiers come from our EF model, never from a request. Check schema as well as connectivity.
            var sql = $"SELECT TOP (0) 1 FROM [{table.GetSchema()}].[{table.GetTableName()}]";
            await database.Database.ExecuteSqlRawAsync(sql, cancellationToken);
            return HealthCheckResult.Healthy();
        }
        // A check that runs out of time is also "not ready". The next check runs a few seconds later.
        catch (Exception exception) when (exception is Microsoft.Data.SqlClient.SqlException or InvalidOperationException or OperationCanceledException)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
