using CZone.Contracts;
using Microsoft.AspNetCore.WebUtilities;
namespace CZone.Web.Models;

public sealed class ReportsViewModel
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? Creator { get; set; }
    public string? Search { get; set; }
    public Guid? Brand { get; set; }
    public Guid? Category { get; set; }
    public bool Low { get; set; }
    public int Page { get; set; }=1;
    public SalesReport? Sales { get; set; }
    public StockReport? Stock { get; set; }
    public IReadOnlyList<LookupDto> Brands { get; set; } = [];
    public IReadOnlyList<LookupDto> Categories { get; set; } = [];
    public string Query(string path, int? page=null) => QueryHelpers.AddQueryString(path,new Dictionary<string,string?>
    { ["from"]=From?.ToString("yyyy-MM-dd"),["to"]=To?.ToString("yyyy-MM-dd"),["creator"]=Creator?.ToString(),["search"]=Search,
        ["brand"]=Brand?.ToString(),["category"]=Category?.ToString(),["low"]=Low.ToString().ToLowerInvariant(),["page"]=(page??Page).ToString() });
}
public sealed class AuditViewModel
{
    public string Service { get; set; }="Orders";
    public string? Actor { get; set; }
    public string? EventAction { get; set; }
    public string? Entity { get; set; }
    public string? Outcome { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int Page { get; set; }=1;
    public PageResult<AuditRow>? Events { get; set; }
    public string Query(string path,int? page=null) => QueryHelpers.AddQueryString(path,new Dictionary<string,string?>
    { ["service"]=Service,["actor"]=Actor,[path.StartsWith("/api/",StringComparison.Ordinal)?"action":"eventAction"]=EventAction,["entity"]=Entity,["outcome"]=Outcome,["from"]=From?.ToString("yyyy-MM-dd"),["to"]=To?.ToString("yyyy-MM-dd"),["page"]=(page??Page).ToString() });
}
