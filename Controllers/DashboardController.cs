using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/dashboard")]
    public class DashboardController : ControllerBase
    {
        private readonly ApunglourdesDbContext _db;
        private readonly IWebHostEnvironment _env; // ✅ FIX: add env
        private const int DASHBOARD_LIMIT = 10;

        // ✅ FIX: inject env
        public DashboardController(ApunglourdesDbContext db, IWebHostEnvironment env)
        {
            _db = db;
            _env = env;
        }

        private int? GetUserIdFromToken()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                User.FindFirst("sub")?.Value;

            return int.TryParse(userIdClaim, out int userId) ? userId : null;
        }

        private string GetEmailFromToken()
        {
            return (User.FindFirst(ClaimTypes.Email)?.Value
                ?? User.FindFirst("email")?.Value
                ?? "").Trim().ToLower();
        }

        private string GetRoleFromToken()
        {
            return (User.FindFirstValue(ClaimTypes.Role)
                ?? User.FindFirstValue("role")
                ?? User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role")
                ?? "").Trim();
        }

        private bool IsAdminOrSuperAdmin()
        {
            var r = GetRoleFromToken();
            return r.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                || r.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        private static TimeZoneInfo GetManilaTimeZone()
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Manila"); }
            catch { return TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time"); }
        }

        // =========================
        // USER DASHBOARD
        // =========================
        [HttpGet("me")]
        public async Task<IActionResult> GetMyDashboard()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            var email = GetEmailFromToken();
            if (string.IsNullOrWhiteSpace(email))
            {
                email = (await _db.Users
                    .Where(u => u.UserId == userId.Value)
                    .Select(u => u.Email)
                    .FirstOrDefaultAsync() ?? "")
                    .Trim().ToLower();
            }

            var donationsQuery = _db.Donations.Where(d => d.UserId == userId.Value);
            var donationsCount = await donationsQuery.CountAsync();
            var donationsTotal = await donationsQuery.SumAsync(d => (decimal?)d.Amount) ?? 0;

            var recentDonations = await donationsQuery
                .OrderByDescending(d => d.CreatedAt)
                .Take(DASHBOARD_LIMIT)
                .Select(d => new
                {
                    d.DonationId,
                    d.DonationType,
                    d.CustomDonationType,
                    d.Amount,
                    d.ReferenceNo,
                    d.CreatedAt
                })
                .ToListAsync();

            var documentsQuery = _db.Documentrequests.Where(r => r.UserId == userId.Value);
            var documentsCount = await documentsQuery.CountAsync();

            var recentDocuments = await documentsQuery
                .OrderByDescending(r => r.CreatedAt)
                .Take(DASHBOARD_LIMIT)
                .Select(r => new
                {
                    r.Id,
                    r.DocumentType,
                    r.NumberOfCopies,
                    r.Status,
                    r.CreatedAt
                })
                .ToListAsync();

            var schedulesQuery = _db.Serviceschedules.Where(s => s.UserId == userId.Value);
            var schedulesCount = await schedulesQuery.CountAsync();

            var recentSchedules = await schedulesQuery
                .OrderByDescending(s => s.CreatedAt)
                .Take(DASHBOARD_LIMIT)
                .Select(s => new
                {
                    s.Id,
                    s.ServiceType,
                    s.ServiceDate,
                    s.ServiceTime,
                    s.Status,
                    s.IsDeleted,
                    s.DeletedAt,
                    s.DeletedBy,
                    s.CreatedAt
                })
                .ToListAsync();

            return Ok(new
            {
                emailUsed = email,
                donations = new { count = donationsCount, totalAmount = donationsTotal, recent = recentDonations },
                documents = new { count = documentsCount, recent = recentDocuments },
                scheduling = new { count = schedulesCount, recent = recentSchedules }
            });
        }

        // =========================
        // USER HISTORY
        // =========================
        [HttpGet("me/history")]
        public async Task<IActionResult> GetMyHistory()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            var donationIds = await _db.Donations.AsNoTracking()
                .Where(d => d.UserId == userId.Value)
                .Select(d => d.DonationId)
                .ToListAsync();

            var documentIds = await _db.Documentrequests.AsNoTracking()
                .Where(r => r.UserId == userId.Value)
                .Select(r => r.Id)
                .ToListAsync();

            var scheduleIds = await _db.Serviceschedules.AsNoTracking()
                .Where(s => s.UserId == userId.Value)
                .Select(s => s.Id)
                .ToListAsync();

            var logs = await _db.Auditlogs.AsNoTracking()
                .Where(a =>
                    (a.PerformedByUserId.HasValue && a.PerformedByUserId.Value == userId.Value)
                    || (a.Entity == "Donation" && a.EntityId.HasValue && donationIds.Contains(a.EntityId.Value))
                    || (a.Entity == "DocumentRequest" && a.EntityId.HasValue && documentIds.Contains(a.EntityId.Value))
                    || (a.Entity == "ServiceSchedule" && a.EntityId.HasValue && scheduleIds.Contains(a.EntityId.Value))
                )
                .OrderByDescending(a => a.PerformedAt)
                .Take(50)
                .ToListAsync();

            var performerIds = logs
                .Select(x => x.PerformedByUserId)
                .Where(x => x.HasValue && x.Value > 0)
                .Select(x => x!.Value)
                .Distinct()
                .ToList();

            var userMap = new Dictionary<int, string>();
            if (performerIds.Count > 0)
            {
                userMap = await _db.Users.AsNoTracking()
                    .Where(u => performerIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.FullName })
                    .ToDictionaryAsync(x => x.UserId, x => x.FullName ?? "");
            }

            var outLogs = logs.Select(a =>
            {
                var performerId = a.PerformedByUserId ?? 0;
                userMap.TryGetValue(performerId, out var fullName);

                return new
                {
                    action = a.Action,
                    entity = a.Entity,
                    entityId = a.EntityId,
                    notes = a.Notes,
                    performedAt = a.PerformedAt,
                    performedByUserId = a.PerformedByUserId,
                    performedByRole = a.PerformedByRole,
                    performedByName = string.IsNullOrWhiteSpace(fullName) ? null : fullName
                };
            }).ToList();

            return Ok(outLogs);
        }

        // =========================
        // BANNERS (PUBLIC VIEW)
        // =========================
        [HttpGet("banners")]
        public IActionResult GetBanners()
        {
            var root = Directory.GetCurrentDirectory();
            var bannersDir = Path.Combine(root, "wwwroot", "uploads", "banners");
            Directory.CreateDirectory(bannersDir);

            var files = Directory.GetFiles(bannersDir)
                .Select(Path.GetFileName)
                .Where(name =>
                    name!.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                    name.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
                )
                .OrderByDescending(x => x)
                .ToList();

            var items = files.Select(fn => new { fileName = fn }).ToList();
            return Ok(new { items });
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

            return Ok(new { message = "Uploaded", id = banner.Id, fileName = banner.FileName });
        }


        // =========================
        // ADMIN TODAY UPDATES
        // =========================
        [HttpGet("admin/today")]
        public async Task<IActionResult> GetAdminTodayUpdates()
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var tz = GetManilaTimeZone();
            var nowUtc = DateTime.UtcNow;
            var nowManila = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz);

            var startManila = nowManila.Date;
            var endManilaExclusive = startManila.AddDays(1);

            var startUtc = TimeZoneInfo.ConvertTimeToUtc(startManila, tz);
            var endUtc = TimeZoneInfo.ConvertTimeToUtc(endManilaExclusive, tz);

            static string ExtractNameFromRemarks(string? remarks)
            {
                if (string.IsNullOrWhiteSpace(remarks)) return "";
                var firstPart = remarks.Split('|')[0]?.Trim() ?? "";
                return firstPart.Replace("Name:", "", StringComparison.OrdinalIgnoreCase).Trim();
            }

            var todaysDonations = await _db.Donations.AsNoTracking()
                .Where(d => d.CreatedAt >= startUtc && d.CreatedAt < endUtc)
                .OrderByDescending(d => d.CreatedAt)
                .Take(30)
                .Select(d => new
                {
                    d.DonationId,
                    d.UserId,
                    d.DonationType,
                    d.CustomDonationType,
                    d.Amount,
                    d.ReferenceNo,
                    d.Remarks,
                    d.CreatedAt
                })
                .ToListAsync();

            var todaysSchedules = await _db.Serviceschedules.AsNoTracking()
                .Where(s => s.CreatedAt >= startUtc && s.CreatedAt < endUtc)
                .OrderByDescending(s => s.CreatedAt)
                .Take(30)
                .Select(s => new
                {
                    s.Id,
                    s.UserId,
                    s.ServiceType,
                    s.ServiceDate,
                    s.ServiceTime,
                    s.Status,
                    s.CreatedAt
                })
                .ToListAsync();

            var todaysDocuments = await _db.Documentrequests.AsNoTracking()
                .Where(r => r.CreatedAt >= startUtc && r.CreatedAt < endUtc)
                .OrderByDescending(r => r.CreatedAt)
                .Take(30)
                .Select(r => new
                {
                    r.Id,
                    r.UserId,
                    r.DocumentType,
                    r.NumberOfCopies,
                    r.Status,
                    r.CreatedAt
                })
                .ToListAsync();

            var userIds = new HashSet<int>();
            foreach (var d in todaysDonations) if (d.UserId.HasValue) userIds.Add(d.UserId.Value);
            foreach (var s in todaysSchedules) if (s.UserId.HasValue) userIds.Add(s.UserId.Value);
            foreach (var r in todaysDocuments) if (r.UserId.HasValue) userIds.Add(r.UserId.Value);

            var userMap = new Dictionary<int, string>();
            if (userIds.Count > 0)
            {
                userMap = await _db.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.FullName })
                    .ToDictionaryAsync(x => x.UserId, x => x.FullName ?? "");
            }

            var donationsOut = todaysDonations.Select(d =>
            {
                userMap.TryGetValue(d.UserId ?? -1, out var fullName);
                var fromRemarks = ExtractNameFromRemarks(d.Remarks);
                var displayName = !string.IsNullOrWhiteSpace(fromRemarks) ? fromRemarks : (fullName ?? "");

                return new
                {
                    d.DonationId,
                    d.UserId,
                    userFullName = string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                    donorDisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName,
                    d.DonationType,
                    d.CustomDonationType,
                    d.Amount,
                    d.ReferenceNo,
                    d.CreatedAt
                };
            }).ToList();

            var schedulesOut = todaysSchedules.Select(s =>
            {
                userMap.TryGetValue(s.UserId ?? -1, out var fullName);
                return new
                {
                    s.Id,
                    s.UserId,
                    userFullName = string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                    s.ServiceType,
                    s.ServiceDate,
                    s.ServiceTime,
                    s.Status,
                    s.CreatedAt
                };
            }).ToList();

            var documentsOut = todaysDocuments.Select(r =>
            {
                userMap.TryGetValue(r.UserId ?? -1, out var fullName);
                return new
                {
                    r.Id,
                    r.UserId,
                    userFullName = string.IsNullOrWhiteSpace(fullName) ? null : fullName,
                    r.DocumentType,
                    r.NumberOfCopies,
                    r.Status,
                    r.CreatedAt
                };
            }).ToList();

            return Ok(new
            {
                manilaDate = startManila.ToString("yyyy-MM-dd"),
                windowUtc = new { startUtc, endUtc },
                totals = new
                {
                    donations = donationsOut.Count,
                    schedules = schedulesOut.Count,
                    documents = documentsOut.Count
                },
                donations = donationsOut,
                schedules = schedulesOut,
                documents = documentsOut
            });
        }
    }
}
