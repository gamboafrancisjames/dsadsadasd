namespace ApungLourdesWebApi.DTOs
{
    public class UserProfileDto
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string PhoneNumber { get; set; } = "";
        public string CompleteAddress { get; set; } = "";
        public string? ProfilePhotoUrl { get; set; }

    }
}
