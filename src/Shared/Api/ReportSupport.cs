using System.Globalization;
using System.Text;
using CZone.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace CZone.Hosting;

public sealed record ReportWindow(DateOnly From, DateOnly To, DateTimeOffset Start, DateTimeOffset End)
{
    public static ReportWindow Create(DateOnly? from, DateOnly? to)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Pakistan Standard Time");
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
        var last = to ?? today;
        if(last < new DateOnly(1900,1,1) || last == DateOnly.MaxValue) throw new ApiFault(400,"VALIDATION_FAILED","Choose dates from 1900 onward and before the maximum date.");
        var first = from ?? DateOnly.FromDayNumber(Math.Max(new DateOnly(1900,1,1).DayNumber,last.DayNumber-6));
        if (last == DateOnly.MaxValue || first < new DateOnly(1900, 1, 1) || last < first || last.DayNumber - first.DayNumber >= 366)
            throw new ApiFault(400, "VALIDATION_FAILED", "Choose an inclusive Karachi date range of at most 366 days, from 1900 onward.");
        return new(first, last, new(TimeZoneInfo.ConvertTimeToUtc(first.ToDateTime(TimeOnly.MinValue), zone)),
            new(TimeZoneInfo.ConvertTimeToUtc(last.AddDays(1).ToDateTime(TimeOnly.MinValue), zone)));
    }
}

public static class ReportCsv
{
    public const int RowLimit = 5000;
    public static string Money(decimal value) => value.ToString("F2", CultureInfo.InvariantCulture);
    public static string Cell(string? value)
    {
        value = (value ?? "").Replace('\0', '\uFFFD');
        var trimmed = value.TrimStart();
        var normalized = trimmed.Normalize(NormalizationForm.FormKC);
        if ((value.Length > 0 && value[0] is '\t' or '\r' or '\n') ||
            (normalized.Length > 0 && normalized[0] is '=' or '+' or '-' or '@')) value = "\t'" + value;
        return '"' + value.Replace("\"", "\"\"") + '"';
    }
    public static byte[] Write(IEnumerable<string[]> rows)
    {
        var result = string.Join("\r\n", rows.Select(row => string.Join(',', row.Select(Cell)))) + "\r\n";
        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(result)];
    }
}

[ApiController,Route("api/v1/audit"),Authorize(Policy=ApiSecurity.Admin),ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
public abstract class AuditControllerBase<TContext, TAudit>(TContext database) : ControllerBase where TContext : DbContext where TAudit : class
{
        [HttpGet]
        public async Task<ActionResult<PageResult<AuditRow>>> Get(CancellationToken cancellationToken, int? page=null, int? pageSize=null, DateOnly? from=null, DateOnly? to=null,
            string? actor=null, string? action=null, string? entity=null, string? outcome=null)
        {
            var number = page ?? 1; var size = pageSize ?? 20; var window = ReportWindow.Create(from, to);
            if (number is < 1 or > 1_000_000 || size is < 1 or > 100 || new[] { actor, action, entity }.Any(value => value?.Length > 100) || outcome?.Length > 50)
                throw new ApiFault(400,"VALIDATION_FAILED","Choose bounded audit filters and a page size up to 100.");
            var query = database.Set<TAudit>().AsNoTracking().Where(item => EF.Property<DateTimeOffset>(item, "OccurredAtUtc") >= window.Start && EF.Property<DateTimeOffset>(item, "OccurredAtUtc") < window.End);
            if (!string.IsNullOrEmpty(actor)) query = query.Where(item => EF.Property<string>(item, "ActorId") == actor);
            if (!string.IsNullOrEmpty(action)) query = query.Where(item => EF.Property<string>(item, "Action") == action);
            if (!string.IsNullOrEmpty(entity)) query = query.Where(item => EF.Property<string>(item, "EntityId") == entity);
            if (!string.IsNullOrEmpty(outcome)) query = query.Where(item => EF.Property<string>(item, "Outcome") == outcome);
            var count = await query.CountAsync(cancellationToken);
            var rows = await query.OrderByDescending(item => EF.Property<DateTimeOffset>(item, "OccurredAtUtc")).ThenBy(item => EF.Property<Guid>(item, "Id"))
                .Skip((number - 1) * size).Take(size).Select(item => new AuditRow(EF.Property<Guid>(item, "Id"), EF.Property<DateTimeOffset>(item, "OccurredAtUtc"),
                    EF.Property<string>(item, "ActorId"), EF.Property<string>(item, "Action"), EF.Property<string>(item, "EntityId"), EF.Property<string>(item, "Outcome"), EF.Property<string>(item, "TraceId"))).ToArrayAsync(cancellationToken);
            return Ok(new PageResult<AuditRow>(rows, count, number, size));
        }
}
