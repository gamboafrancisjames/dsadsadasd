using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AuditLogsController : ControllerBase
    {
        private readonly IAuditLogService _audit;

        public AuditLogsController(IAuditLogService audit)
        {
            _audit = audit;
        }

        private bool IsAdminOrSuperAdmin()
        {
            var role =
                User.FindFirst(ClaimTypes.Role)?.Value ??
                User.FindFirst("role")?.Value ??
                "";

            return role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                || role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsSuperAdmin()
        {
            var role =
                User.FindFirst(ClaimTypes.Role)?.Value ??
                User.FindFirst("role")?.Value ??
                "";

            return role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        private static string? NormalizeModule(string? module)
        {
            if (string.IsNullOrWhiteSpace(module)) return null;

            var m = module.Trim();

            if (m.Equals("All", StringComparison.OrdinalIgnoreCase)) return null;

            // aliases (keep old behavior)
            if (m.Equals("Schedule", StringComparison.OrdinalIgnoreCase)) return "Scheduling";
            if (m.Equals("Docs", StringComparison.OrdinalIgnoreCase)) return "Documents";
            if (m.Equals("Donation", StringComparison.OrdinalIgnoreCase)) return "Donations";

            // ✅ support frontend option
            if (m.Equals("WordOfGod", StringComparison.OrdinalIgnoreCase)) return "WordOfGod";

            return m;
        }

        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] AuditLogQueryDto query)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            query.Module = NormalizeModule(query.Module);

            var items = await _audit.GetAsync(query);
            return Ok(items);
        }

        [HttpDelete("clear")]
        public async Task<IActionResult> ClearAll()
        {
            if (!IsSuperAdmin()) return Forbid();

            var deleted = await _audit.ClearAllAsync();
            return Ok(new { deleted });
        }
    }
}
