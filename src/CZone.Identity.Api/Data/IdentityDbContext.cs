using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CZone.Identity.Api.Data;

public sealed class StaffUser : IdentityUser<Guid>
{
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class ServiceClient
{
    public string ClientId { get; set; } = "";
    public string CredentialHash { get; set; } = "";
    public string Scope { get; set; } = "inventory.reservations";
    public bool IsActive { get; set; } = true;
}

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

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : IdentityDbContext<StaffUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<ServiceClient> ServiceClients => Set<ServiceClient>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        base.OnModelCreating(model);
        model.HasDefaultSchema("identity");
        model.Entity<StaffUser>().Property(user => user.CreatedAtUtc).HasPrecision(3);
        model.Entity<StaffUser>().HasIndex(user => user.NormalizedEmail).IsUnique();
        model.Entity<ServiceClient>(entity =>
        {
            entity.HasKey(client => client.ClientId);
            entity.Property(client => client.ClientId).HasMaxLength(100);
            entity.Property(client => client.CredentialHash).HasMaxLength(1000).IsRequired();
            entity.Property(client => client.Scope).HasMaxLength(100).IsRequired();
        });
        model.Entity<AuditEvent>(entity =>
        {
            entity.Property(audit => audit.ActorId).HasMaxLength(100).IsRequired();
            entity.Property(audit => audit.Action).HasMaxLength(100).IsRequired();
            entity.Property(audit => audit.EntityId).HasMaxLength(100).IsRequired();
            entity.Property(audit => audit.Outcome).HasMaxLength(50).IsRequired();
            entity.Property(audit => audit.TraceId).HasMaxLength(32).IsRequired();
            entity.HasIndex(audit => audit.OccurredAtUtc);
        });
    }
}

// EF CLI uses administrator Windows authentication; running APIs will use restricted credentials.
public sealed class IdentityDesignFactory : IDesignTimeDbContextFactory<IdentityDbContext>
{
    public IdentityDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<IdentityDbContext>()
        .UseSqlServer("Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=CZoneIdentityDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=False",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")).Options);
}
