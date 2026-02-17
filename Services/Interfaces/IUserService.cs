using ApungLourdesWebApi.DTOs;

namespace ApungLourdesWebApi.Services.Interfaces
{
    public interface IUserService
    {
        Task<IEnumerable<UserDto>> GetAllUsersAsync();
        Task<UserDto?> GetUserByIdAsync(int id);
        Task<UserDto> CreateUserAsync(UserDto dto);
        Task<UserDto?> UpdateUserAsync(int id, UserDto dto);
        Task<bool> DeleteUserAsync(int id);

        // ✅ User Settings (current logged-in user)
        Task<UserProfileDto?> GetMyProfileAsync(int userId);
        Task<UserProfileDto?> UpdateMyProfileAsync(int userId, UpdateUserProfileDto dto);
        Task<bool> ChangeMyPasswordAsync(int userId, ChangePasswordDto dto);

        // ✅ Optional endpoints (no DB changes needed right now)
        Task<NotificationPreferencesDto> GetMyNotificationPrefsAsync(int userId);
        Task<NotificationPreferencesDto> UpdateMyNotificationPrefsAsync(int userId, NotificationPreferencesDto dto);

        Task<bool> ContactAdminAsync(int userId, ContactAdminDto dto);
    }
}
