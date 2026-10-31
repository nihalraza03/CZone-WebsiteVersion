using CZone.Hosting;
using CZone.Identity.Api.Data;
namespace CZone.Identity.Api.Controllers;
public sealed class AuditController(IdentityDbContext database) : AuditControllerBase<IdentityDbContext,AuditEvent>(database);
