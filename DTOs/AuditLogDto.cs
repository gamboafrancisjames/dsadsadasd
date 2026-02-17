using System;

namespace ApungLourdesWebApi.DTOs
{
    public class AuditLogDto
    {
        public int AuditLogId { get; set; }
        public string Action { get; set; } = "";
        public string Entity { get; set; } = "";
        public int? EntityId { get; set; }

        public string? OldValue { get; set; }
        public string? NewValue { get; set; }

        public int? PerformedByUserId { get; set; }
        public string PerformedByRole { get; set; } = "";

        public DateTime PerformedAt { get; set; }

        // ✅ NEW (safe optional): display name of admin
        public string? PerformedByName { get; set; }
    }

    public class AuditLogQueryDto
    {
        public string? Module { get; set; }      // Scheduling / Documents / Donations / WordOfGod / etc.
        public int? AdminUserId { get; set; }    // maps to PerformedByUserId
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
    }
}
