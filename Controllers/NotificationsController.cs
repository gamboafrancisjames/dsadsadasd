using ApungLourdesWebApi.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/notifications")]
    public class NotificationsController : ControllerBase
    {
        private readonly ApunglourdesDbContext _db;

        public NotificationsController(ApunglourdesDbContext db)
        {
            _db = db;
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

        // ✅ GET /api/notifications/my?take=30
        [HttpGet("my")]
        public async Task<IActionResult> GetMy([FromQuery] int take = 30)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            if (take <= 0) take = 30;
            if (take > 100) take = 100;

            var unreadCount = await _db.Notifications
                .Where(n => n.UserId == userId.Value && !n.IsRead)
                .CountAsync();

            var items = await _db.Notifications
                .Where(n => n.UserId == userId.Value)
                .OrderByDescending(n => n.CreatedAt)
                .Take(take)
                .Select(n => new
                {
                    n.NotificationId,
                    n.Type,
                    n.Title,
                    n.Message,
                    n.IsRead,
                    n.CreatedAt
                })
                .ToListAsync();

            return Ok(new { unreadCount, items });
        }

        // ✅ PUT /api/notifications/{id}/read
        [HttpPut("{id:int}/read")]
        public async Task<IActionResult> MarkRead(int id)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            var notif = await _db.Notifications
                .FirstOrDefaultAsync(n => n.NotificationId == id && n.UserId == userId.Value);

            if (notif == null) return NotFound();

            if (!notif.IsRead)
            {
                notif.IsRead = true;
                await _db.SaveChangesAsync();
            }

            return Ok(new { message = "Marked as read." });
        }

        // ✅ PUT /api/notifications/read-all
        [HttpPut("read-all")]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            var list = await _db.Notifications
                .Where(n => n.UserId == userId.Value && !n.IsRead)
                .ToListAsync();

            if (list.Count == 0)
                return Ok(new { message = "No unread notifications." });

            foreach (var n in list) n.IsRead = true;
            await _db.SaveChangesAsync();

            return Ok(new { message = "All marked as read.", updated = list.Count });
        }
    }
}
