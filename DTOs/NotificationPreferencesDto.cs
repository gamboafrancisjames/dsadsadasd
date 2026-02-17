namespace ApungLourdesWebApi.DTOs
{
    public class NotificationPreferencesDto
    {
        public bool EmailDonations { get; set; } = true;
        public bool EmailScheduleApprovals { get; set; } = true;
        public bool EmailDocumentApprovals { get; set; } = true;
    }
}
