using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DocumentRequestController : ControllerBase
    {
        private readonly IDocumentRequestService _service;
        private readonly IAuditLogService _audit;
        private readonly ApunglourdesDbContext _db;

        public DocumentRequestController(
            IDocumentRequestService service,
            IAuditLogService audit,
            ApunglourdesDbContext db)
        {
            _service = service;
            _audit = audit;
            _db = db;
        }

        private int? GetUserIdFromToken()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                User.FindFirst("sub")?.Value;

            return int.TryParse(userIdClaim, out int userId) ? userId : null;
        }

        private string GetActorName()
        {
            return
                User.FindFirstValue("name") ??
                User.FindFirstValue(ClaimTypes.Name) ??
                User.FindFirstValue(ClaimTypes.Email) ??
                User.FindFirstValue("email") ??
                "unknown";
        }

        private string GetActorRole()
        {
            return
                User.FindFirstValue(ClaimTypes.Role) ??
                User.FindFirstValue("role") ??
                "";
        }

        private bool IsAdmin()
        {
            var role =
                User.FindFirst(ClaimTypes.Role)?.Value ??
                User.FindFirst("role")?.Value ??
                "";

            return role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                || role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        private static string MapDocumentStatusToAction(string newStatus)
        {
            var s = (newStatus ?? "").Trim().ToLowerInvariant();

            if (s == "ready" || s == "readyforpickup" || s == "ready_for_pickup") return "Ready";
            if (s == "claimed") return "Claimed";
            if (s == "rejected" || s == "reject") return "Rejected";
            if (s == "deleted" || s == "delete") return "Deleted";

            return "StatusUpdated";
        }

        // ✅ SAFE: notification insert (never breaks request)
        private async Task TryNotifyAsync(int userId, string type, string title, string message, int? createdByUserId)
        {
            try
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = userId,
                    Type = string.IsNullOrWhiteSpace(type) ? "General" : type,
                    Title = title ?? "",
                    Message = message ?? "",
                    IsRead = false,
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = createdByUserId
                });

                await _db.SaveChangesAsync();
            }
            catch { }
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (!IsAdmin()) return Forbid();
            return Ok(await _service.GetAllAsync());
        }

        [HttpGet("my")]
        public async Task<IActionResult> GetMy()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            return Ok(await _service.GetByUserIdAsync(userId.Value));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var dto = await _service.GetByIdAsync(id);
            return dto == null ? NotFound() : Ok(dto);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] DocumentRequestDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            if (dto.UserId == null || dto.UserId == 0)
                dto.UserId = userId.Value;

            var created = await _service.AddAsync(dto);
            return Ok(created);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] DocumentRequestDto dto)
        {
            var updated = await _service.UpdateAsync(id, dto);
            if (updated == null) return NotFound();

            if (IsAdmin())
            {
                var actorId = GetUserIdFromToken() ?? 0;
                await _audit.AddAsync(
                    module: "Documents",
                    action: "Edited",
                    entityType: "DocumentRequest",
                    entityId: id,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"DocumentRequest #{id} edited",
                    details: null
                );
            }

            return Ok(updated);
        }

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] JsonElement body)
        {
            if (!IsAdmin()) return Forbid();

            string? status = null;

            if (body.ValueKind == JsonValueKind.String)
            {
                status = body.GetString();
            }
            else if (body.ValueKind == JsonValueKind.Object)
            {
                if (body.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String)
                    status = s.GetString();
            }

            var before = await _service.GetByIdAsync(id);
            var oldStatus = before?.Status ?? "";
            var targetUserId = before?.UserId ?? 0;

            var newStatus = (status ?? "").Trim();
            var updated = await _service.UpdateStatusAsync(id, newStatus);

            if (updated == null)
                return BadRequest(new { message = "Invalid status, record not found, or record already Deleted." });

            var action = MapDocumentStatusToAction(newStatus);

            var actorId = GetUserIdFromToken() ?? 0;

            await _audit.AddAsync(
                module: "Documents",
                action: action,
                entityType: "DocumentRequest",
                entityId: id,
                actorUserId: actorId,
                actorName: GetActorName(),
                actorRole: GetActorRole(),
                summary: $"DocumentRequest #{id}: '{oldStatus}' -> '{newStatus}'",
                details: null
            );

            // ✅ NOTIFY USER (Ready/Claimed/Rejected)
            if (targetUserId > 0)
            {
                var title = "Document Request Update";
                var msg = action switch
                {
                    "Ready" => $"Your document request is now Ready For Pickup. (Request #{id})",
                    "Claimed" => $"Your document request was marked as Claimed. (Request #{id})",
                    "Rejected" => $"Your document request was Rejected. (Request #{id})",
                    _ => $"Your document request status changed to '{updated.Status}'. (Request #{id})"
                };

                await TryNotifyAsync(
                    userId: targetUserId,
                    type: "DocumentRequest",
                    title: title,
                    message: msg,
                    createdByUserId: actorId
                );
            }

            return Ok(updated);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!IsAdmin()) return Forbid();

            await _service.DeleteAsync(id);

            var actorId = GetUserIdFromToken() ?? 0;
            await _audit.AddAsync(
                module: "Documents",
                action: "Deleted",
                entityType: "DocumentRequest",
                entityId: id,
                actorUserId: actorId,
                actorName: GetActorName(),
                actorRole: GetActorRole(),
                summary: $"DocumentRequest #{id} deleted (soft)",
                details: null
            );

            return NoContent();
        }
    }
}
