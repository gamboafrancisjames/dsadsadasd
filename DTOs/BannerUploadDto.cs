using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace ApungLourdesWebApi.DTOs
{
    public class BannerUploadDto
    {
        [Required]
        public IFormFile File { get; set; } = null!;
    }
}
