using Microsoft.AspNetCore.Identity;

namespace CZone.Identity.Api.Data;

public static class DevelopmentSeeder
{
    public static async Task RunAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<StaffUser>>();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await using var transaction = await database.Database.BeginTransactionAsync();
        foreach (var roleName in new[] { "Admin", "InventoryManager", "Cashier" })
        {
            if (!await roles.RoleExistsAsync(roleName))
                Require(await roles.CreateAsync(new IdentityRole<Guid>(roleName) { Id = Guid.NewGuid() }));
        }
        foreach (var account in new[] { ("admin", "Admin", "AdminPassword"), ("inventory", "InventoryManager", "InventoryPassword"), ("cashier", "Cashier", "CashierPassword") })
        {
            // Explicit bootstrap does not reset passwords, reenable users or undo role changes.
            if (await users.FindByNameAsync(account.Item1) is not null) continue;
            var password = configuration[$"Seed:{account.Item3}"]
                ?? throw new InvalidOperationException("Missing seed credentials. Run Initialize-LocalSecrets.ps1.");
            var user = new StaffUser
            {
                Id = Guid.NewGuid(), UserName = account.Item1,
                Email = $"{account.Item1}@czone.example.invalid", LockoutEnabled = true
            };
            Require(await users.CreateAsync(user, password));
            Require(await users.AddToRoleAsync(user, account.Item2));
            database.AuditEvents.Add(new AuditEvent
            {
                ActorId = "local-setup", Action = "DemoAccountCreated", EntityId = user.Id.ToString(), Outcome = "Succeeded"
            });
        }
        if (!await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(database.ServiceClients, client => client.ClientId == "czone-orders"))
        {
            var secret = configuration["Seed:OrdersServiceSecret"] ?? throw new InvalidOperationException("Missing Orders machine credential.");
            var client = new ServiceClient { ClientId = "czone-orders" };
            client.CredentialHash = new PasswordHasher<ServiceClient>().HashPassword(client, secret);
            database.ServiceClients.Add(client);
        }
        await database.SaveChangesAsync();
        await transaction.CommitAsync();
        Console.WriteLine("Identity demo roles/accounts are ready. Existing accounts were preserved; no passwords printed.");
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException("Identity seed failed: " + string.Join(", ", result.Errors.Select(error => error.Code)));
    }
}
