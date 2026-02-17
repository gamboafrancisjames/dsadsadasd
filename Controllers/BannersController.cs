using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class BannersController : ControllerBase
    {
        private readonly ApunglourdesDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly IAuditLogService _audit;

        public BannersController(ApunglourdesDbContext db, IWebHostEnvironment env, IAuditLogService audit)
        {
            _db = db;
            _env = env;
            _audit = audit;
        }

        private int? GetUserIdFromToken()
        {
            var raw =
                User.FindFirstValue(ClaimTypes.NameIdentifier) ??
                User.FindFirstValue("sub");

            return int.TryParse(raw, out var id) ? id : null;
        }

        private string GetActorName()
        {
            return User.FindFirstValue(ClaimTypes.Name) ??
                   User.FindFirstValue(ClaimTypes.Email) ??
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
            var role =
                User.FindFirst(ClaimTypes.Role)?.Value ??
                User.FindFirst("role")?.Value ??
                User.FindFirst("Role")?.Value ??
                User.FindFirst("userRole")?.Value ??
                "";

            role = role?.ToLowerInvariant() ?? "";
            return role.Contains("admin");
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var items = await _db.Banners
                .OrderByDescending(b => b.CreatedAt)
                .Select(b => new
                {
                    id = b.Id,
                    fileName = b.FileName,
                    createdAt = b.CreatedAt,
                    fullUrl = $"{Request.Scheme}://{Request.Host}/uploads/banners/{b.FileName}"
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpPost("upload")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> Upload([FromForm] BannerUploadDto dto)
        {
            if (!IsAdminOrSuperAdmin())
                return Forbid("Only Admin/SuperAdmin can upload banners.");

            var file = dto.File;
            if (file == null || file.Length == 0) return BadRequest("No file uploaded.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            var allowed = new[] { ".png", ".jpg", ".jpeg", ".webp" };
            if (!allowed.Contains(ext)) return BadRequest("Invalid file type.");

            var folder = Path.Combine(_env.WebRootPath, "uploads", "banners");
            Directory.CreateDirectory(folder);

            var safeName = $"{Guid.NewGuid():N}{ext}";
            var savePath = Path.Combine(folder, safeName);

            using (var fs = new FileStream(savePath, FileMode.Create))
                await file.CopyToAsync(fs);

            var banner = new Banner
            {
                FileName = safeName,
                CreatedAt = DateTime.UtcNow
            };

            _db.Banners.Add(banner);
            await _db.SaveChangesAsync();

            // ✅ Audit log (Admin/SuperAdmin only)
            try
            {
                var actorId = GetUserIdFromToken() ?? 0;
                await _audit.AddAsync(
                    module: "Banners",
                    action: "Uploaded",
                    entityType: "Banner",
                    entityId: banner.Id,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Banner uploaded (ID: {banner.Id})",
                    details: $"File: {banner.FileName}"
                );
            }
            catch { }

            return Ok(new { message = "Uploaded", id = banner.Id, fileName = banner.FileName });
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!IsAdminOrSuperAdmin())
                return Forbid("Only Admin/SuperAdmin can delete banners.");

            var banner = await _db.Banners.FirstOrDefaultAsync(x => x.Id == id);
            if (banner == null) return NotFound("Banner not found.");

            var filePath = Path.Combine(_env.WebRootPath, "uploads", "banners", banner.FileName);
            if (System.IO.File.Exists(filePath))
                System.IO.File.Delete(filePath);

            _db.Banners.Remove(banner);
            await _db.SaveChangesAsync();

            // ✅ Audit log
            try
            {
                var actorId = GetUserIdFromToken() ?? 0;
                await _audit.AddAsync(
                    module: "Banners",
                    action: "Deleted",
                    entityType: "Banner",
                    entityId: id,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Banner deleted (ID: {id})",
                    details: $"File: {banner.FileName}"
                );
            }
            catch { }

            return Ok(new { message = "Deleted" });
        }
    }
}
