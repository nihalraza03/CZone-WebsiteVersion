using Microsoft.EntityFrameworkCore;

namespace CZone.Hosting;

public static class WorkflowSql
{
    public static async Task<DateTimeOffset> UtcNowAsync(DbContext database, CancellationToken cancellationToken)
        => new(DateTime.SpecifyKind(await database.Database.SqlQuery<DateTime>($"SELECT SYSUTCDATETIME() AS [Value]")
            .SingleAsync(cancellationToken), DateTimeKind.Utc));

    // SQL transaction-owned locks also protect absent rows (reserve versus release/tombstone).
    public static Task LockAsync(DbContext database, string resource, CancellationToken cancellationToken)
        => database.Database.ExecuteSqlInterpolatedAsync($"""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=1000;
            IF @result < 0 THROW 51001, 'Workflow resource busy.', 1;
            """, cancellationToken);
}
