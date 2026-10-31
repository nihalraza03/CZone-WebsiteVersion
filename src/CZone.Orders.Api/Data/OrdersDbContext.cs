using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CZone.Orders.Api.Data;

// The audit schema is real; checkout tables arrive with the durable workflow in milestone 3.
public sealed class AuditEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string ActorId { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityId { get; set; } = "";
    public string Outcome { get; set; } = "";
    public string TraceId { get; set; } = "";
}

public sealed class OrdersDbContext(DbContextOptions<OrdersDbContext> options) : DbContext(options)
{
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("orders");
        model.Entity<AuditEvent>(entity =>
        {
            entity.Property(item => item.ActorId).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Action).HasMaxLength(100).IsRequired();
            entity.Property(item => item.EntityId).HasMaxLength(100).IsRequired();
            entity.Property(item => item.Outcome).HasMaxLength(50).IsRequired();
            entity.Property(item => item.TraceId).HasMaxLength(32).IsRequired();
            entity.HasIndex(item => item.OccurredAtUtc);
        });
    }
}

public sealed class OrdersDesignFactory : IDesignTimeDbContextFactory<OrdersDbContext>
{
    public OrdersDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<OrdersDbContext>()
        .UseSqlServer("Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=CZoneOrdersDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=False",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")).Options);
}
