using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace ApungLourdesWebApi.Services.Implementations
{
    public class AuditLogService : IAuditLogService
    {
        private readonly ApunglourdesDbContext _db;

        public AuditLogService(ApunglourdesDbContext db)
        {
            _db = db;
        }

        public async Task AddAsync(
            string module, string action, string entityType, int? entityId,
            int actorUserId, string actorName, string actorRole,
            string summary, string? details = null)
        {
            var safeModule = (module ?? "").Trim();
            var safeEntityType = (entityType ?? "").Trim();

            // ✅ FIX: must be valid C# (no stray chars)
            var entity = $"{safeModule}:{safeEntityType}".Trim(':');

            if (string.IsNullOrWhiteSpace(entity))
                entity = safeEntityType.Length > 0 ? safeEntityType : "Unknown";

            var notes = JsonSerializer.Serialize(new
            {
                actorName = actorName ?? "",
                summary = summary ?? "",
                details = details
            });

            var log = new Auditlog
            {
                Action = action ?? "",
                Entity = entity,
                EntityId = entityId,
                OldValue = null,
                NewValue = null,
                PerformedByUserId = actorUserId == 0 ? null : actorUserId,
                PerformedByRole = actorRole ?? "",
                PerformedAt = DateTime.UtcNow,
                Notes = notes
            };

            _db.Auditlogs.Add(log);
            await _db.SaveChangesAsync();
        }

        public async Task<IEnumerable<AuditLogDto>> GetAsync(AuditLogQueryDto query)
        {
            var q = _db.Auditlogs.AsNoTracking().AsQueryable();

            // ✅ Layer 2 Safety Net (SQL-safe / EF-translatable)
            // Avoid StringComparison overloads that can cause MySQL EF translation issues.
            q = q.Where(x =>
                !(
                    (x.PerformedByRole ?? "").ToLower() == "user"
                    && EF.Functions.Like((x.Entity ?? ""), "Donations:%")
                    && (x.Action ?? "").ToLower() == "created"
                )
            );

            if (!string.IsNullOrWhiteSpace(query.Module))
            {
                var prefix = query.Module.Trim() + ":";
                q = q.Where(x => x.Entity != null && x.Entity.StartsWith(prefix));
            }

            if (query.AdminUserId.HasValue)
                q = q.Where(x => x.PerformedByUserId == query.AdminUserId.Value);

            if (query.From.HasValue)
                q = q.Where(x => x.PerformedAt >= query.From.Value);

            if (query.To.HasValue)
                q = q.Where(x => x.PerformedAt <= query.To.Value);

            var items = await q
                .OrderByDescending(x => x.PerformedAt)
                .Take(500)
                .ToListAsync();

            var userIds = items
                .Where(x => x.PerformedByUserId.HasValue)
                .Select(x => x.PerformedByUserId!.Value)
                .Distinct()
                .ToList();

            Dictionary<int, string> userNameMap = new();
            if (userIds.Count > 0)
            {
                userNameMap = await _db.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.FullName })
                    .ToDictionaryAsync(x => x.UserId, x => x.FullName ?? "");
            }

            static string ExtractActorNameFromNotes(string? notes)
            {
                if (string.IsNullOrWhiteSpace(notes)) return "";
                try
                {
                    using var doc = JsonDocument.Parse(notes);
                    if (doc.RootElement.TryGetProperty("actorName", out var n))
                        return (n.GetString() ?? "").Trim();
                }
                catch { }
                return "";
            }

            return items.Select(x =>
            {
                var nameFromNotes = ExtractActorNameFromNotes(x.Notes);

                var nameFromUser =
                    x.PerformedByUserId.HasValue && userNameMap.TryGetValue(x.PerformedByUserId.Value, out var nm)
                        ? (nm ?? "")
                        : "";

                var finalName = !string.IsNullOrWhiteSpace(nameFromNotes) ? nameFromNotes : nameFromUser;

                return new AuditLogDto
                {
                    AuditLogId = x.AuditLogId,
                    Action = x.Action ?? "",
                    Entity = x.Entity ?? "",
                    EntityId = x.EntityId,
                    OldValue = x.OldValue,
                    NewValue = x.NewValue,
                    PerformedByUserId = x.PerformedByUserId,
                    PerformedByRole = x.PerformedByRole ?? "",
                    PerformedAt = x.PerformedAt,
                    PerformedByName = string.IsNullOrWhiteSpace(finalName) ? null : finalName
                };
            });
        }

        public async Task<int> ClearAllAsync()
        {
            var logs = await _db.Auditlogs.ToListAsync();
            if (logs.Count == 0) return 0;

            _db.Auditlogs.RemoveRange(logs);
            await _db.SaveChangesAsync();
            return logs.Count;
        }
    }
}
