using CZone.Hosting;
using CZone.Orders.Api.Data;
namespace CZone.Orders.Api.Controllers;
public sealed class AuditController(OrdersDbContext database) : AuditControllerBase<OrdersDbContext,AuditEvent>(database);
