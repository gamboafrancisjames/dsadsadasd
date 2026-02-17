namespace ApungLourdesWebApi.DTOs
{
    public class CreateUserDto
    {
        public string FullName { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public int RoleId { get; set; }

        // ✅ Add these (match DB columns)
        public string? CompleteAddress { get; set; }
        public string? PhoneNumber { get; set; }
    }
}
