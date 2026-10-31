using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CZone.Orders.Api.Data;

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
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("orders");
        model.Entity<Order>(entity =>
        {
            entity.Property(item => item.OrderNumber).HasMaxLength(40).IsRequired();
            entity.HasIndex(item => item.OrderNumber).IsUnique();
            entity.HasIndex(item => new { item.CreatedByUserId, item.IdempotencyKey }).IsUnique();
            entity.Property(item => item.RequestFingerprint).HasMaxLength(64).IsFixedLength().IsRequired();
            entity.Property(item => item.CustomerName).HasMaxLength(150).IsRequired();
            entity.Property(item => item.PhoneCiphertext).HasMaxLength(40).IsRequired();
            entity.Property(item => item.PhoneNonce).HasMaxLength(12).IsRequired();
            entity.Property(item => item.PhoneTag).HasMaxLength(16).IsRequired();
            entity.Property(item => item.PhoneKeyId).HasMaxLength(40).IsRequired();
            entity.Property(item => item.MaskedPhone).HasMaxLength(30).IsRequired();
            entity.Property(item => item.CartJson).HasMaxLength(15000).IsRequired();
            entity.Property(item => item.State).HasMaxLength(20).IsRequired();
            entity.Property(item => item.Intent).HasMaxLength(20).IsRequired();
            entity.Property(item => item.FailureCode).HasMaxLength(50);
            entity.Property(item => item.LastSafeError).HasMaxLength(50);
            entity.Property(item => item.OriginTraceParent).HasMaxLength(100);
            entity.Property(item => item.Version).IsRowVersion();
            foreach (var name in new[] { nameof(Order.Subtotal), nameof(Order.DiscountAmount), nameof(Order.GrandTotal),
                         nameof(Order.PaidAmount), nameof(Order.InitialPaidAmount), nameof(Order.ExpectedGrandTotal) })
                entity.Property<decimal>(name).HasPrecision(18, 2);
            entity.HasMany(item => item.Items).WithOne().HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(item => new { item.Intent, item.NextAttemptAtUtc, item.LeaseUntilUtc });
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Order_State", "[State] IN ('Pending','Confirming','Confirmed','Failed','Cancelled')");
                table.HasCheckConstraint("CK_Order_Intent", "[Intent] IN ('Reserve','Commit','Release','Done')");
                table.HasCheckConstraint("CK_Order_Money", "[Subtotal]>=0 AND [DiscountAmount]>=0 AND [InitialPaidAmount]>=0 AND [ExpectedGrandTotal]>=0 AND [GrandTotal]>=0 AND [PaidAmount]>=0 AND [PaidAmount]<=[GrandTotal]");
                table.HasCheckConstraint("CK_Order_FinalTotals", "[State] NOT IN ('Confirming','Confirmed') OR ([GrandTotal]=[Subtotal]-[DiscountAmount] AND [DiscountAmount]<=[Subtotal])");
                table.HasCheckConstraint("CK_Order_Phone", "DATALENGTH([PhoneNonce])=12 AND DATALENGTH([PhoneTag])=16 AND [PhoneFormatVersion]=1");
            });
        });
        model.Entity<OrderItem>(entity =>
        {
            entity.HasKey(item => new { item.OrderId, item.ProductId });
            entity.Property(item => item.Sku).HasMaxLength(50).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(150).IsRequired();
            entity.Property(item => item.UnitPrice).HasPrecision(18, 2);
            entity.Property(item => item.LineTotal).HasPrecision(18, 2);
            entity.ToTable(table => table.HasCheckConstraint("CK_OrderItem_Money", "[Quantity]>0 AND [UnitPrice]>0 AND [LineTotal]>0"));
        });
        model.Entity<Payment>(entity =>
        {
            entity.Property(item => item.Kind).HasMaxLength(20).IsRequired();
            entity.Property(item => item.Amount).HasPrecision(18, 2);
            entity.HasIndex(item => new { item.OrderId, item.IdempotencyKey }).IsUnique();
            entity.HasIndex(item => new { item.OrderId, item.Kind }).IsUnique().HasFilter("[Kind]='Initial'");
            entity.HasOne<Order>().WithMany().HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.ToTable(table => table.HasCheckConstraint("CK_Payment_Amount", "[Amount]>0"));
        });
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
