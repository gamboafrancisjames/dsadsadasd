using System;

namespace ApungLourdesWebApi.Models
{
    public class Banner
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
