using System;

namespace ApungLourdesWebApi.Models
{
    public partial class Notification
    {
        public int NotificationId { get; set; }

        public int UserId { get; set; }

        // ex: "DonationInvite", "ScheduleApproval", "DocumentApproval"
        public string Type { get; set; } = "General";

        public string Title { get; set; } = "";

        public string Message { get; set; } = "";

        // DB: tinyint(1) default 0
        public bool IsRead { get; set; } = false;

        // DB: timestamp default current_timestamp()
        public DateTime CreatedAt { get; set; }

        // Optional: which admin triggered this
        public int? CreatedByUserId { get; set; }

        // FK navigation
        public virtual User User { get; set; } = null!;
    }
}
