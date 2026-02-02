using ApungLourdesWebApi.DTOs;

namespace ApungLourdesWebApi.Services.Interfaces
{
    public interface IDonationService
    {
        Task<IEnumerable<DonationDto>> GetAllAsync();
        Task<DonationDto?> GetByIdAsync(int id);

        Task<DonationDto> AddAsync(int userId, CreateDonationDto dto);

        // ✅ NEW: update
        Task<DonationDto?> UpdateAsync(int id, UpdateDonationDto dto, int? modifiedBy);

        Task DeleteAsync(int id);
    }
}
