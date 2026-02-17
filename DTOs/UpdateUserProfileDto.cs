namespace ApungLourdesWebApi.DTOs
{
    public class UpdateUserProfileDto
    {
        public string FullName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string PhoneNumber { get; set; } = "";
        public string CompleteAddress { get; set; } = "";
    }
}
