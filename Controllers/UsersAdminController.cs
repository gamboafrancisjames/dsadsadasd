using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Repositories;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ApungLourdesWebApi.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/admin/users")]
    public class AdminUsersController : ControllerBase
    {
        private readonly IRepository<User> _userRepo;
        private readonly ApunglourdesDbContext _db;
        private readonly IAuditLogService _audit;

        public AdminUsersController(IRepository<User> userRepo, ApunglourdesDbContext db, IAuditLogService audit)
        {
            _userRepo = userRepo;
            _db = db;
            _audit = audit;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllUsers()
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var users = await _userRepo.GetAllAsync();
            var callerRole = GetCallerRole();

            if (callerRole == "Admin")
                users = users.Where(u => u.RoleId == 2).ToList();

            var list = users
                .Select(u => new
                {
                    u.UserId,
                    u.FullName,
                    u.Email,
                    u.RoleId,
                    u.CreatedAt,
                    u.IsApproved,
                    u.Status
                })
                .OrderByDescending(u => u.CreatedAt);

            return Ok(list);
        }

        [HttpGet("pending")]
        public async Task<IActionResult> GetPendingUsers()
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var users = await _userRepo.GetAllAsync();
            var callerRole = GetCallerRole();

            if (callerRole == "Admin")
                users = users.Where(u => u.RoleId == 2).ToList();

            var pending = users
                .Where(u => (u.Status ?? "").Trim().Equals("Pending", StringComparison.OrdinalIgnoreCase))
                .Select(u => new
                {
                    u.UserId,
                    u.FullName,
                    u.Email,
                    u.RoleId,
                    u.CreatedAt,
                    u.IsApproved,
                    u.Status
                })
                .OrderByDescending(u => u.CreatedAt);

            return Ok(pending);
        }

        [HttpPut("{id:int}/approve")]
        public async Task<IActionResult> ApproveUser(int id)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var user = await _userRepo.GetByIdAsync(id);
            if (user == null) return NotFound(new { message = "User not found." });

            if (GetCallerRole() == "Admin" && user.RoleId != 2)
                return Forbid();

            user.IsApproved = true;
            user.Status = "Approved";
            user.ModifiedAt = DateTime.UtcNow;

            await _userRepo.UpdateAsync(user);

            return Ok(new { message = "User approved." });
        }

        [HttpPut("{id:int}/decline")]
        public async Task<IActionResult> DeclineUser(int id)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var user = await _userRepo.GetByIdAsync(id);
            if (user == null) return NotFound(new { message = "User not found." });

            if (GetCallerRole() == "Admin" && user.RoleId != 2)
                return Forbid();

            await _userRepo.DeleteAsync(id);
            return Ok(new { message = "User declined and deleted." });
        }

        // ✅ SuperAdmin ONLY (Admin must not deactivate/reactivate users)
        [HttpPut("{id:int}/deactivate")]
        public async Task<IActionResult> Deactivate(int id)
        {
            if (GetCallerRole() != "SuperAdmin") return Forbid("SuperAdmin only.");

            var user = await _userRepo.GetByIdAsync(id);
            if (user == null) return NotFound(new { message = "User not found." });

            if (user.RoleId == 3)
                return BadRequest(new { message = "Cannot deactivate a SuperAdmin account." });

            user.IsApproved = false;
            user.Status = "Deactivated";
            user.ModifiedAt = DateTime.UtcNow;

            await _userRepo.UpdateAsync(user);

            return Ok(new { message = "Account deactivated." });
        }

        // ✅ SuperAdmin ONLY
        [HttpPut("{id:int}/reactivate")]
        public async Task<IActionResult> Reactivate(int id)
        {
            if (GetCallerRole() != "SuperAdmin") return Forbid("SuperAdmin only.");

            var user = await _userRepo.GetByIdAsync(id);
            if (user == null) return NotFound(new { message = "User not found." });

            if (user.RoleId == 3)
                return BadRequest(new { message = "Cannot change SuperAdmin status here." });

            user.IsApproved = true;
            user.Status = "Approved";
            user.ModifiedAt = DateTime.UtcNow;

            await _userRepo.UpdateAsync(user);

            return Ok(new { message = "Account reactivated." });
        }

        [HttpPost("{id:int}/donation-invite")]
        public async Task<IActionResult> SendDonationInviteToUser(int id)
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var user = await _userRepo.GetByIdAsync(id);
            if (user == null) return NotFound(new { message = "User not found." });

            if (!user.IsApproved || !string.Equals(user.Status, "Approved", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { message = "User is not approved." });

            var adminId = GetUserIdFromToken();
            var now = DateTime.UtcNow;

            var notif = new Notification
            {
                UserId = user.UserId,
                Type = "DonationInvite",
                Title = "Support the Church 💜",
                Message = "The church is inviting you to give an online donation if you are able. Go to Online Giving to donate. Thank you and God bless.",
                IsRead = false,
                CreatedAt = now,
                CreatedByUserId = adminId
            };

            _db.Notifications.Add(notif);
            await _db.SaveChangesAsync();

            // ✅ Audit log: donation invite sent
            try
            {
                var actorId = adminId ?? 0;
                await _audit.AddAsync(
                    module: "Donations",
                    action: "Invited",
                    entityType: "DonationInvite",
                    entityId: user.UserId,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetCallerRole(),
                    summary: $"Donation invite sent to User #{user.UserId}",
                    details: $"NotificationId: {notif.NotificationId}"
                );
            }
            catch { }

            return Ok(new { message = "Donation invite sent." });
        }

        [HttpPost("donation-invite-all")]
        public async Task<IActionResult> SendDonationInviteToAll()
        {
            if (!IsAdminOrSuperAdmin()) return Forbid();

            var users = await _userRepo.GetAllAsync();
            var adminId = GetUserIdFromToken();
            var now = DateTime.UtcNow;

            var approvedUsers = users
                .Where(u =>
                    u.IsApproved &&
                    string.Equals(u.Status, "Approved", StringComparison.OrdinalIgnoreCase) &&
                    u.RoleId == 2
                )
                .ToList();

            if (approvedUsers.Count == 0)
                return Ok(new { message = "No approved users to invite." });

            var createdNotifs = 0;

            foreach (var u in approvedUsers)
            {
                _db.Notifications.Add(new Notification
                {
                    UserId = u.UserId,
                    Type = "DonationInvite",
                    Title = "Support the Church 💜",
                    Message = "The church is inviting you to give an online donation if you are able. Go to Online Giving to donate. Thank you and God bless.",
                    IsRead = false,
                    CreatedAt = now,
                    CreatedByUserId = adminId
                });

                createdNotifs++;
            }

            await _db.SaveChangesAsync();

            // ✅ Audit log: invite all
            try
            {
                var actorId = adminId ?? 0;
                await _audit.AddAsync(
                    module: "Donations",
                    action: "InvitedAll",
                    entityType: "DonationInvite",
                    entityId: null,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetCallerRole(),
                    summary: $"Donation invite sent to {approvedUsers.Count} users",
                    details: null
                );
            }
            catch { }

            return Ok(new { message = $"Donation invite sent to {approvedUsers.Count} users." });
        }

        // ------------------- helpers -------------------
        private int? GetUserIdFromToken()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                User.FindFirst("sub")?.Value;

            return int.TryParse(userIdClaim, out int userId) ? userId : null;
        }

        private string GetActorName()
        {
            return User.FindFirstValue(ClaimTypes.Name) ??
                   User.FindFirstValue(ClaimTypes.Email) ??
                   "unknown";
        }

        private string GetCallerRole()
        {
            var role =
                User.FindFirst(ClaimTypes.Role)?.Value ??
                User.FindFirst("role")?.Value ??
                User.FindFirst("http://schemas.microsoft.com/ws/2008/06/identity/claims/role")?.Value ??
                "";

            if (role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase)) return "SuperAdmin";
            if (role.Equals("Admin", StringComparison.OrdinalIgnoreCase)) return "Admin";
            return "";
        }

        private bool IsAdminOrSuperAdmin()
        {
            var r = GetCallerRole();
            return r == "Admin" || r == "SuperAdmin";
        }
    }
}
