using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class AmanuController : ControllerBase
    {
        private readonly IAmanuService _service;
        private readonly IAuditLogService _audit;

        public AmanuController(IAmanuService service, IAuditLogService audit)
        {
            _service = service;
            _audit = audit;
        }

        private int GetActorId() =>
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub"), out var id) ? id : 0;

        private string GetActorName() =>
            User.FindFirstValue("name") ??
            User.FindFirstValue(ClaimTypes.Name) ??
            User.FindFirstValue(ClaimTypes.Email) ??
            User.FindFirstValue("email") ??
            "unknown";

        private string GetActorRole() =>
            User.FindFirstValue(ClaimTypes.Role) ??
            User.FindFirstValue("role") ??
            "";

        private bool IsAdminOrSuperAdmin()
        {
            var r = (GetActorRole() ?? "").Trim().ToLowerInvariant();
            return r == "admin" || r == "superadmin";
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<AmanuDto>>> GetAll() =>
            Ok(await _service.GetAllAsync());

        [HttpGet("{id}")]
        public async Task<ActionResult<AmanuDto>> GetById(int id)
        {
            var item = await _service.GetByIdAsync(id);
            return item == null ? NotFound() : Ok(item);
        }

        [HttpPost]
        public async Task<ActionResult<AmanuDto>> Create(AmanuDto dto)
        {
            // ✅ prevent normal users from creating Word of God items
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var item = await _service.AddAsync(dto);

            // ✅ audit should NEVER break create
            try
            {
                await _audit.AddAsync(
                    module: "WordOfGod",
                    action: "Created",
                    entityType: "Amanu",
                    entityId: item.Id,
                    actorUserId: GetActorId(),
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Amanu #{item.Id} created",
                    details: $"Type: {dto.Type}, Title: {dto.Title}"
                );
            }
            catch { }

            return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<AmanuDto>> Update(int id, AmanuDto dto)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var updated = await _service.UpdateAsync(id, dto);
            if (updated == null) return NotFound();

            // ✅ audit should NEVER break update
            try
            {
                await _audit.AddAsync(
                    module: "WordOfGod",
                    action: "Edited",
                    entityType: "Amanu",
                    entityId: id,
                    actorUserId: GetActorId(),
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Amanu #{id} edited",
                    details: $"Type: {dto.Type}, Title: {dto.Title}"
                );
            }
            catch { }

            return Ok(updated);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            await _service.DeleteAsync(id);

            // ✅ audit should NEVER break delete
            try
            {
                await _audit.AddAsync(
                    module: "WordOfGod",
                    action: "Deleted",
                    entityType: "Amanu",
                    entityId: id,
                    actorUserId: GetActorId(),
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Amanu #{id} deleted",
                    details: null
                );
            }
            catch { }

            return NoContent();
        }
    }
}
