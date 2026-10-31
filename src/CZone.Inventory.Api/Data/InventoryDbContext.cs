using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CZone.Inventory.Api.Data;

public sealed class Brand
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public byte[] Version { get; set; } = [];
}

public sealed class Category
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string NormalizedName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public byte[] Version { get; set; } = [];
}

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Sku { get; set; } = "";
    public string NormalizedSku { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public Guid BrandId { get; set; }
    public Guid CategoryId { get; set; }
    public Brand Brand { get; set; } = null!;
    public Category Category { get; set; } = null!;
    public decimal UnitPrice { get; set; }
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public int ReorderThreshold { get; set; }
    public string? ImageKey { get; set; }
    public bool IsActive { get; set; } = true;
    public byte[] Version { get; set; } = [];
}

public sealed class StockAdjustment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int Delta { get; set; }
    public string Reason { get; set; } = "";
    public string ActorId { get; set; } = "";
    public Guid IdempotencyKey { get; set; }
    public string RequestFingerprint { get; set; } = "";
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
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

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockAdjustment> StockAdjustments => Set<StockAdjustment>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<ReservationItem> ReservationItems => Set<ReservationItem>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("inventory");
        model.Entity<Reservation>(entity =>
        {
            entity.HasKey(item => item.OrderId);
            entity.Property(item => item.State).HasMaxLength(20).IsRequired();
            entity.Property(item => item.RequestFingerprint).HasMaxLength(64).IsFixedLength();
            entity.HasMany(item => item.Items).WithOne().HasForeignKey(item => item.OrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(item => new { item.State, item.ExpiresAtUtc });
            entity.ToTable(table => table.HasCheckConstraint("CK_Reservation_State", "[State] IN ('Active','Committed','Released','Expired')"));
        });
        model.Entity<ReservationItem>(entity =>
        {
            entity.HasKey(item => new { item.OrderId, item.ProductId });
            entity.Property(item => item.Sku).HasMaxLength(50).IsRequired();
            entity.Property(item => item.Name).HasMaxLength(150).IsRequired();
            entity.Property(item => item.UnitPrice).HasPrecision(18, 2);
            entity.HasOne<Product>().WithMany().HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_ReservationItem_Values", "[Quantity] > 0 AND [UnitPrice] > 0"));
        });
        model.Entity<Brand>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(150).IsRequired();
            entity.Property(item => item.NormalizedName).HasMaxLength(150).IsRequired();
            entity.HasIndex(item => item.NormalizedName).IsUnique();
            entity.Property(item => item.Version).IsRowVersion();
        });
        model.Entity<Category>(entity =>
        {
            entity.Property(item => item.Name).HasMaxLength(150).IsRequired();
            entity.Property(item => item.NormalizedName).HasMaxLength(150).IsRequired();
            entity.HasIndex(item => item.NormalizedName).IsUnique();
            entity.Property(item => item.Version).IsRowVersion();
        });
        model.Entity<Product>(entity =>
        {
            entity.Property(item => item.Sku).HasMaxLength(50).IsRequired();
            entity.Property(item => item.NormalizedSku).HasMaxLength(50).IsRequired();
            entity.HasIndex(item => item.NormalizedSku).IsUnique();
            entity.HasIndex(item => new { item.IsActive, item.Name });
            entity.Property(item => item.Name).HasMaxLength(150).IsRequired();
            entity.Property(item => item.Description).HasMaxLength(2000);
            entity.Property(item => item.UnitPrice).HasPrecision(18, 2);
            entity.Property(item => item.ImageKey).HasMaxLength(100);
            entity.Property(item => item.Version).IsRowVersion();
            entity.HasOne(item => item.Brand).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(item => item.Category).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Product_Price", "[UnitPrice] > 0");
                table.HasCheckConstraint("CK_Product_Stock", "[OnHand] >= 0 AND [Reserved] >= 0 AND [Reserved] <= [OnHand]");
                table.HasCheckConstraint("CK_Product_Reorder", "[ReorderThreshold] >= 0");
            });
        });
        model.Entity<StockAdjustment>(entity =>
        {
            entity.Property(item => item.Reason).HasMaxLength(500).IsRequired();
            entity.Property(item => item.ActorId).HasMaxLength(100).IsRequired();
            entity.Property(item => item.RequestFingerprint).HasMaxLength(64).IsFixedLength().IsRequired();
            entity.HasIndex(item => new { item.ActorId, item.IdempotencyKey }).IsUnique();
            entity.HasOne(item => item.Product).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table => table.HasCheckConstraint("CK_Adjustment_Delta", "[Delta] <> 0"));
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

public sealed class InventoryDesignFactory : IDesignTimeDbContextFactory<InventoryDbContext>
{
    public InventoryDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<InventoryDbContext>()
        .UseSqlServer("Server=tcp:127.0.0.1,1433;HostNameInCertificate=localhost;Database=CZoneInventoryDb;Integrated Security=True;Encrypt=True;TrustServerCertificate=False",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "infra")).Options);
}
