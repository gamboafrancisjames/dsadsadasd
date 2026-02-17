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
    public class DonationController : ControllerBase
    {
        private readonly IDonationService _service;
        private readonly IAuditLogService _audit;

        public DonationController(IDonationService service, IAuditLogService audit)
        {
            _service = service;
            _audit = audit;
        }

        private int? GetUserIdFromToken()
        {
            var raw =
                User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                User.FindFirstValue("sub") ??
                User.FindFirstValue("UserId") ??
                User.FindFirstValue("userid");

            return int.TryParse(raw, out var id) ? id : null;
        }

        private string GetActorName()
        {
            return User.FindFirstValue("name") ??
                   User.FindFirstValue(ClaimTypes.Name) ??
                   User.FindFirstValue(ClaimTypes.Email) ??
                   User.FindFirstValue("email") ??
                   "unknown";
        }

        private string GetActorRole()
        {
            return User.FindFirstValue(ClaimTypes.Role) ??
                   User.FindFirstValue("role") ??
                   "";
        }

        private bool IsAdminOrSuperAdmin()
        {
            var role = GetActorRole();
            return role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                || role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var data = await _service.GetAllAsync();
            return Ok(data);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var data = await _service.GetByIdAsync(id);
            if (data == null) return NotFound();
            return Ok(data);
        }

        // ✅ USER submits online giving
        // ✅ RULE: DO NOT add audit log here (user donation should not appear in admin audit logs)
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateDonationDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid token.");

            var created = await _service.AddAsync(userId.Value, dto);

            // ❌ No audit for user online donation (Layer 1)
            return Ok(created);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateDonationDto dto)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var actorId = GetUserIdFromToken() ?? 0;

            var updated = await _service.UpdateAsync(id, dto, actorId);
            if (updated == null) return NotFound();

            try
            {
                await _audit.AddAsync(
                    module: "Donations",
                    action: "Updated",
                    entityType: "Donation",
                    entityId: id,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Donation #{id} updated",
                    details: $"Amount: {updated.Amount}, Type: {updated.DonationType}, Ref: {updated.ReferenceNo}"
                );
            }
            catch { }

            return Ok(updated);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var actorId = GetUserIdFromToken() ?? 0;

            await _service.DeleteAsync(id);

            try
            {
                await _audit.AddAsync(
                    module: "Donations",
                    action: "Deleted",
                    entityType: "Donation",
                    entityId: id,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Donation #{id} deleted",
                    details: null
                );
            }
            catch { }

            return Ok(new { message = "Donation deleted." });
        }
    }
}
