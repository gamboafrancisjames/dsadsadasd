namespace ApungLourdesWebApi.DTOs
{
    public class DashboardUpdatesDto
    {
        public DateTime FromUtc { get; set; }
        public DateTime ToUtc { get; set; }

        public int NewDonationsCount { get; set; }
        public int NewSchedulesCount { get; set; }

        public List<DashboardDonationUpdateDto> LatestDonations { get; set; } = new();
        public List<DashboardScheduleUpdateDto> LatestSchedules { get; set; } = new();
    }

    public class DashboardDonationUpdateDto
    {
        public int DonationId { get; set; }
        public decimal Amount { get; set; }
        public string DonationType { get; set; } = "";
        public string? CustomDonationType { get; set; }
        public string? Remarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? DonationDate { get; set; }
    }

    public class DashboardScheduleUpdateDto
    {
        public int Id { get; set; }
        public string ServiceType { get; set; } = "";
        public string Status { get; set; } = "";
        public string ClientFirstName { get; set; } = "";
        public string ClientLastName { get; set; } = "";
        public DateTime ServiceDate { get; set; }
        public string? ServiceTime { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
