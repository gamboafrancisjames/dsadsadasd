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
    public class TransactionController : ControllerBase
    {
        private readonly ApunglourdesDbContext _db;
        private readonly IAuditLogService _audit;

        public TransactionController(ApunglourdesDbContext db, IAuditLogService audit)
        {
            _db = db;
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

        public class UpdateTransactionStatusDto
        {
            public string? Status { get; set; }
        }

        // ✅ PUT /api/transaction/{id}/status
        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateTransactionStatusDto body)
        {
            if (!IsAdminOrSuperAdmin())
                return Forbid();

            if (body == null || string.IsNullOrWhiteSpace(body.Status))
                return BadRequest("Status is required.");

            var actorId = GetUserIdFromToken() ?? 0;

            var tx = await _db.Transactions
                .Include(t => t.Donation)
                .FirstOrDefaultAsync(t => t.TransactionId == id);

            if (tx == null)
                return NotFound(new { message = "Transaction not found." });

            var oldStatus = (tx.Status ?? "").Trim();
            var newStatus = body.Status.Trim();

            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Pending", "Approved", "Rejected"
            };

            if (!allowed.Contains(newStatus))
                return BadRequest(new { message = "Invalid status. Allowed: Pending, Approved, Rejected." });

            if (string.Equals(oldStatus, newStatus, StringComparison.OrdinalIgnoreCase))
                return Ok(new { message = "No changes.", transactionId = tx.TransactionId, status = tx.Status });

            tx.Status = newStatus;
            tx.ModifiedAt = DateTime.UtcNow;
            tx.ModifiedBy = actorId;

            await _db.SaveChangesAsync();

            try
            {
                await _audit.AddAsync(
                    module: "Donations",
                    action: newStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) ? "Approved"
                          : newStatus.Equals("Rejected", StringComparison.OrdinalIgnoreCase) ? "Rejected"
                          : "StatusUpdated",
                    entityType: "Transaction",
                    entityId: tx.TransactionId,
                    actorUserId: actorId,
                    actorName: GetActorName(),
                    actorRole: GetActorRole(),
                    summary: $"Transaction #{tx.TransactionId}: '{oldStatus}' -> '{newStatus}'",
                    details: $"DonationId: {tx.DonationId}, ReferenceNo: {tx.ReferenceNo}, PaymentMethod: {tx.PaymentMethod}"
                );
            }
            catch { }

            var donatorUserId = tx.Donation?.UserId ?? 0;
            if (donatorUserId > 0)
            {
                var title = "Donation Update";
                var msg = newStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase)
                    ? $"Your donation has been Approved. (Transaction #{tx.TransactionId})"
                    : newStatus.Equals("Rejected", StringComparison.OrdinalIgnoreCase)
                        ? $"Your donation has been Rejected. (Transaction #{tx.TransactionId})"
                        : $"Your donation status changed to '{newStatus}'. (Transaction #{tx.TransactionId})";

                await TryNotifyAsync(donatorUserId, "Donation", title, msg, actorId);
            }

            return Ok(new
            {
                message = "Transaction status updated.",
                transactionId = tx.TransactionId,
                oldStatus,
                newStatus
            });
        }
    }
}
