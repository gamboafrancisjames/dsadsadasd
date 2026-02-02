namespace ApungLourdesWebApi.DTOs
{
    // ============================
    // RESPONSE DTO (Admin/Dashboard sees)
    // ============================
    public class DonationDto
    {
        public int DonationId { get; set; }
        public int? UserId { get; set; }

        public decimal Amount { get; set; }

        // Offering / Kapaldanan / KAPASALAMATAN / Other
        public string DonationType { get; set; } = null!;

        // Only when DonationType == "Other"
        public string? CustomDonationType { get; set; }

        public string? ReferenceNo { get; set; }
        public string? Remarks { get; set; }

        public DateTime? DonationDate { get; set; }

        public DateTime CreatedAt { get; set; }
    }

    // ============================
    // CREATE DTO (User submits)
    // ============================
    public class CreateDonationDto
    {
        public decimal Amount { get; set; }

        // Offering / Kapaldanan / KAPASALAMATAN / Other
        public string DonationType { get; set; } = null!;

        public string? CustomDonationType { get; set; }

        public string? ReferenceNo { get; set; }
        public string? Remarks { get; set; }

        public DateTime? DonationDate { get; set; }
    }

    // ============================
    // UPDATE DTO (Admin PUT)
    // ============================
    public class UpdateDonationDto
    {
        public decimal Amount { get; set; }

        public string? Remarks { get; set; }

        // Optional edits
        public string? DonationType { get; set; }
        public string? CustomDonationType { get; set; }
        public DateTime? DonationDate { get; set; }
    }
}
