using System;

namespace ApungLourdesWebApi.Models
{
    public partial class Auditlog
    {
        public int AuditLogId { get; set; }
        public string Action { get; set; } = null!;
        public string Entity { get; set; } = null!;
        public int? EntityId { get; set; }

        public string? OldValue { get; set; }
        public string? NewValue { get; set; }

        public int? PerformedByUserId { get; set; }
        public string? PerformedByRole { get; set; }

        public DateTime PerformedAt { get; set; }
        public string? Notes { get; set; }
    }
}
