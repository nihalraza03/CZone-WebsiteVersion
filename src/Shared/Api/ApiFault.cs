using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CZone.Hosting;

public sealed class ApiFault(int status, string code, string detail) : Exception(detail)
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}

public sealed class ApiExceptionFilter(ILogger<ApiExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        var fault = context.Exception as ApiFault;
        if (context.Exception is DbUpdateConcurrencyException)
        {
            BusinessMetrics.VersionConflicts.Add(1);
            fault = new ApiFault(412, "VERSION_CONFLICT", "This record changed. Reload it before saving again.");
        }
        // EF can wrap transient SQL errors in InvalidOperationException -> DbUpdateException -> SqlException.
        SqlException? sql = null;
        for (Exception? error = context.Exception; error is not null; error = error.InnerException)
            if (error is SqlException found) { sql = found; break; }
        if (sql is not null)
        {
            fault = sql.Number switch
            {
                2601 or 2627 => new ApiFault(409, "DUPLICATE_VALUE", "A record with that unique value already exists."),
                547 => new ApiFault(409, "INVALID_REFERENCE", "A referenced record or database constraint prevents this change."),
                1205 or 51001 => new ApiFault(409, "RETRY_REQUIRED", "Another change conflicted with this one. Retry the operation."),
                _ => new ApiFault(503, "DEPENDENCY_UNAVAILABLE", "The database is unavailable. Try again shortly.")
            };
            logger.LogWarning(new EventId(3001, "DatabaseRequestFailed"), "Database operation failed with SQL error {SqlError}", sql.Number);
        }
        if (fault is null) return;
        context.Result = new ObjectResult(new ProblemDetails
        {
            Status = fault.Status, Title = fault.Message,
            Extensions = { ["code"] = fault.Code, ["traceId"] = Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier }
        }) { StatusCode = fault.Status };
        context.ExceptionHandled = true;
    }
}
