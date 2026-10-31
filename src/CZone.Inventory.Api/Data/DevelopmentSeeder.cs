using Microsoft.EntityFrameworkCore;

namespace CZone.Inventory.Api.Data;

public static class DevelopmentSeeder
{
    public static async Task RunAsync(InventoryDbContext database)
    {
        await using var transaction = await database.Database.BeginTransactionAsync();
        var brand = await database.Brands.SingleOrDefaultAsync(item => item.NormalizedName == "CZONE DEMO");
        if (brand is null)
        {
            brand = new Brand { Name = "CZone Demo", NormalizedName = "CZONE DEMO" };
            database.Brands.Add(brand);
        }
        var category = await database.Categories.SingleOrDefaultAsync(item => item.NormalizedName == "DEMO ACCESSORIES");
        if (category is null)
        {
            category = new Category { Name = "Demo accessories", NormalizedName = "DEMO ACCESSORIES" };
            database.Categories.Add(category);
        }
        foreach (var fixture in new[]
        {
            (Sku: "DEMO-KEYBOARD-01", Name: "Demo mechanical keyboard", Price: 7500m, Stock: 15, Reorder: 3),
            (Sku: "DEMO-MOUSE-01", Name: "Demo wireless mouse", Price: 2500m, Stock: 2, Reorder: 5),
            (Sku: "DEMO-HEADSET-01", Name: "Demo USB headset", Price: 4500m, Stock: 8, Reorder: 3)
        })
        {
            if (await database.Products.AnyAsync(product => product.NormalizedSku == fixture.Sku)) continue;
            var product = new Product
            {
                Sku = fixture.Sku, NormalizedSku = fixture.Sku, Name = fixture.Name,
                Brand = brand, Category = category, UnitPrice = fixture.Price,
                OnHand = fixture.Stock, ReorderThreshold = fixture.Reorder,
                Description = "Synthetic development fixture. This is not recovered legacy inventory."
            };
            database.Products.Add(product);
            database.AuditEvents.Add(new AuditEvent
            {
                ActorId = "local-setup", Action = "DemoProductCreated", EntityId = product.Id.ToString(), Outcome = "Succeeded"
            });
        }
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine("Synthetic Inventory fixtures are ready. Existing catalog values were preserved.");
    }
}
