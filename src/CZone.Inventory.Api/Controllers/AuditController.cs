using CZone.Hosting;
using CZone.Inventory.Api.Data;
namespace CZone.Inventory.Api.Controllers;
public sealed class AuditController(InventoryDbContext database) : AuditControllerBase<InventoryDbContext,AuditEvent>(database);
