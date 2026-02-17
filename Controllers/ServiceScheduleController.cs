using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.IO;
using System.Linq;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ServiceScheduleController : ControllerBase
    {
        private readonly IServiceScheduleService _service;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogService _audit;
        private readonly ApunglourdesDbContext _db;

        public ServiceScheduleController(
            IServiceScheduleService service,
            IWebHostEnvironment env,
            IAuditLogService audit,
            ApunglourdesDbContext db)
        {
            _service = service;
            _env = env;
            _audit = audit;
            _db = db;
        }

        private int? GetUserIdFromToken()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                User.FindFirst("sub")?.Value ??
                User.FindFirst("UserId")?.Value ??
                User.FindFirst("userid")?.Value;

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

        private bool IsAdminOrSuperAdmin()
        {
            var role = GetActorRole();
            return role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                || role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        private static string MapScheduleStatusToAction(string newStatus)
        {
            var s = (newStatus ?? "").Trim().ToLowerInvariant();

            if (s == "approved" || s == "accepted") return "Approved";
            if (s == "rejected" || s == "declined") return "Rejected";
            if (s == "pending") return "Pending";
            if (s == "completed") return "Completed";
            if (s == "cancelled" || s == "canceled") return "Cancelled";

            return "StatusUpdated";
        }

        // ✅ SAFE: notification insert (never breaks schedule update)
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
            var data = await _service.GetAllAsync();
            return Ok(data);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id, [FromQuery] bool includeRequirements = false)
        {
            var data = await _service.GetByIdAsync(id, includeRequirements);
            if (data == null) return NotFound();
            return Ok(data);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ServiceScheduleDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid token.");

            dto.UserId = userId.Value;

            if (string.IsNullOrWhiteSpace(dto.Status))
                dto.Status = "Pending";

            var created = await _service.AddAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = created.Id, includeRequirements = false }, created);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] ServiceScheduleDto dto)
        {
            ServiceScheduleDto? before = null;
            try { before = await _service.GetByIdAsync(id, includeRequirements: false); } catch { }

            var updated = await _service.UpdateAsync(id, dto);
            if (updated == null) return NotFound();

            if (IsAdminOrSuperAdmin())
            {
                try
                {
                    var actorIdNullable = GetUserIdFromToken();
                    var actorId = actorIdNullable ?? 0;

                    var oldStatus = (before?.Status ?? "").Trim();
                    var newStatus = (updated.Status ?? dto.Status ?? "").Trim();

                    var statusChanged =
                        !string.IsNullOrWhiteSpace(newStatus) &&
                        !string.Equals(oldStatus, newStatus, StringComparison.OrdinalIgnoreCase);

                    var action = statusChanged ? MapScheduleStatusToAction(newStatus) : "Edited";

                    var summary = statusChanged
                        ? $"Schedule #{id}: '{oldStatus}' -> '{newStatus}'"
                        : $"Schedule #{id} edited";

                    var details =
                        $"ServiceType: {(updated.ServiceType ?? before?.ServiceType ?? "")}, " +
                        $"Client: {(updated.ClientFirstName ?? before?.ClientFirstName ?? "")} {(updated.ClientLastName ?? before?.ClientLastName ?? "")}, " +
                        $"Date: {updated.ServiceDate}, Time: {(updated.ServiceTime ?? before?.ServiceTime ?? "")}";

                    await _audit.AddAsync(
                        module: "Scheduling",
                        action: action,
                        entityType: "ServiceSchedule",
                        entityId: id,
                        actorUserId: actorId,
                        actorName: GetActorName(),
                        actorRole: GetActorRole(),
                        summary: summary,
                        details: details
                    );

                    // ✅ NOTIFY USER only if we have a real UserId
                    var targetUserId = updated.UserId ?? 0;
                    if (statusChanged && targetUserId > 0)
                    {
                        var title = "Schedule Update";
                        var msg = action switch
                        {
                            "Approved" => $"Your schedule request was Approved. (Schedule #{id})",
                            "Rejected" => $"Your schedule request was Rejected. (Schedule #{id})",
                            _ => $"Your schedule status changed to '{newStatus}'. (Schedule #{id})"
                        };

                        await TryNotifyAsync(
                            userId: targetUserId,
                            type: "ServiceSchedule",
                            title: title,
                            message: msg,
                            createdByUserId: actorIdNullable
                        );
                    }
                }
                catch { }
            }

            return Ok(updated);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            await _service.DeleteAsync(id);

            if (IsAdminOrSuperAdmin())
            {
                try
                {
                    var actorId = GetUserIdFromToken() ?? 0;
                    await _audit.AddAsync(
                        module: "Scheduling",
                        action: "Deleted",
                        entityType: "ServiceSchedule",
                        entityId: id,
                        actorUserId: actorId,
                        actorName: GetActorName(),
                        actorRole: GetActorRole(),
                        summary: $"Schedule #{id} deleted (soft)",
                        details: null
                    );
                }
                catch { }
            }

            return Ok(new { message = "Schedule soft-deleted." });
        }

        // ✅ FIXED: Get requirements for a schedule (uses your real model + DbSet)
        [HttpGet("{scheduleId:int}/requirements")]
        public async Task<IActionResult> GetRequirements(int scheduleId)
        {
            try
            {
                var reqs = await _db.Serviceschedulerequirements
                    .Where(r => r.ServiceScheduleId == scheduleId)
                    .OrderByDescending(r => r.Id)
                    .Select(r => new
                    {
                        id = r.Id,
                        requirementType = r.RequirementType,
                        filePath = r.FilePath
                    })
                    .ToListAsync();

                return Ok(reqs);
            }
            catch
            {
                return Ok(Array.Empty<object>());
            }
        }

        // ✅ Upload requirement photo (and save DB record)
        [HttpPost("{scheduleId:int}/requirements/upload")]
        [RequestSizeLimit(20_000_000)]
        public async Task<IActionResult> UploadRequirement(int scheduleId)
        {
            var file = Request.Form.Files.GetFile("File") ?? Request.Form.Files.GetFile("file");
            var requirementType = Request.Form["RequirementType"].FirstOrDefault()
                               ?? Request.Form["requirementType"].FirstOrDefault();

            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file uploaded (expected key: File or file)." });

            if (string.IsNullOrWhiteSpace(requirementType))
                return BadRequest(new { message = "RequirementType is missing (expected key: RequirementType or requirementType)." });

            // ✅ allow images only (same as your UI expectation)
            var allowedExt = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExt.Contains(ext))
                return BadRequest(new { message = "Invalid file type. Allowed: JPG, PNG, WEBP." });

            var uploadsRoot = Path.Combine(_env.WebRootPath ?? "wwwroot", "uploads", "schedules", scheduleId.ToString());
            Directory.CreateDirectory(uploadsRoot);

            var safeType = new string(requirementType.Trim().Where(char.IsLetterOrDigit).ToArray());
            if (string.IsNullOrWhiteSpace(safeType)) safeType = "requirement";

            var fileName = $"{safeType}_{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}{ext}";
            var diskPath = Path.Combine(uploadsRoot, fileName);

            using (var stream = new FileStream(diskPath, FileMode.Create))
            {
                await file.CopyToAsync(stream);
            }

            var relativeUrl = $"/uploads/schedules/{scheduleId}/{fileName}";
            var absoluteUrl = $"{Request.Scheme}://{Request.Host}{relativeUrl}";

            int? newId = null;

            try
            {
                var entity = new Serviceschedulerequirement
                {
                    ServiceScheduleId = scheduleId,
                    RequirementType = requirementType.Trim(),
                    FilePath = relativeUrl,

                    // your model requires these (non-null)
                    CreatedBy = GetActorName(),
                    CreatedAt = DateTime.UtcNow
                };

                _db.Serviceschedulerequirements.Add(entity);
                await _db.SaveChangesAsync();
                newId = entity.Id;
            }
            catch
            {
                // ignore DB save failure, still return file info
            }

            return Ok(new
            {
                id = newId,
                scheduleId,
                requirementType,
                fileName,
                url = absoluteUrl,
                path = relativeUrl,
                filePath = relativeUrl
            });
        }
    }
}
