using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Repositories;
using ApungLourdesWebApi.Services.Interfaces;
using AutoMapper;

namespace ApungLourdesWebApi.Services.Implementations
{
    public class UserService : IUserService
    {
        private readonly IRepository<User> _repo;
        private readonly IMapper _mapper;

        // ✅ in-memory prefs fallback (won’t break even without DB table)
        // NOTE: This resets on app restart. If you want persistence, we’ll add a table later.
        private static readonly Dictionary<int, NotificationPreferencesDto> _prefs = new();

        public UserService(IRepository<User> repo, IMapper mapper)
        {
            _repo = repo;
            _mapper = mapper;
        }

        public async Task<IEnumerable<UserDto>> GetAllUsersAsync()
        {
            var users = await _repo.GetAllAsync();
            return _mapper.Map<IEnumerable<UserDto>>(users);
        }

        public async Task<UserDto?> GetUserByIdAsync(int id)
        {
            var user = await _repo.GetByIdAsync(id);
            if (user == null) return null;
            return _mapper.Map<UserDto>(user);
        }

        public async Task<UserDto> CreateUserAsync(UserDto dto)
        {
            var user = _mapper.Map<User>(dto);
            var created = await _repo.AddAsync(user);
            return _mapper.Map<UserDto>(created);
        }

        public async Task<UserDto?> UpdateUserAsync(int id, UserDto dto)
        {
            var existing = await _repo.GetByIdAsync(id);
            if (existing == null) return null;

            _mapper.Map(dto, existing);
            var updated = await _repo.UpdateAsync(existing);
            return _mapper.Map<UserDto>(updated);
        }

        public async Task<bool> DeleteUserAsync(int id) => await _repo.DeleteAsync(id);

        // =============================
        // ✅ USER SETTINGS
        // =============================

        public async Task<UserProfileDto?> GetMyProfileAsync(int userId)
        {
            var user = await _repo.GetByIdAsync(userId);
            if (user == null) return null;

            return new UserProfileDto
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber ?? "",
                CompleteAddress = user.CompleteAddress ?? ""
            };
        }

        public async Task<UserProfileDto?> UpdateMyProfileAsync(int userId, UpdateUserProfileDto dto)
        {
            var user = await _repo.GetByIdAsync(userId);
            if (user == null) return null;

            // ✅ null-safe assignments (prevents CS8602 + avoids accidental null overwrites)
            user.FullName = dto.FullName ?? user.FullName;
            user.Email = dto.Email ?? user.Email;
            user.PhoneNumber = dto.PhoneNumber ?? user.PhoneNumber ?? "";
            user.CompleteAddress = dto.CompleteAddress ?? user.CompleteAddress ?? "";
            user.ModifiedAt = DateTime.UtcNow;

            var updated = await _repo.UpdateAsync(user);

            return new UserProfileDto
            {
                UserId = updated.UserId,
                FullName = updated.FullName,
                Email = updated.Email,
                PhoneNumber = updated.PhoneNumber ?? "",
                CompleteAddress = updated.CompleteAddress ?? ""
            };
        }

        public async Task<bool> ChangeMyPasswordAsync(int userId, ChangePasswordDto dto)
        {
            var user = await _repo.GetByIdAsync(userId);
            if (user == null) return false;

            var current = dto.CurrentPassword ?? string.Empty;
            var next = dto.NewPassword ?? string.Empty;

            // ✅ verify current password using BCrypt (matches AuthService behavior)
            if (string.IsNullOrWhiteSpace(user.PasswordHash) ||
                !BCrypt.Net.BCrypt.Verify(current, user.PasswordHash))
                return false;

            // ✅ store new hashed password
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(next);
            user.ModifiedAt = DateTime.UtcNow;

            await _repo.UpdateAsync(user);
            return true;
        }

        public Task<NotificationPreferencesDto> GetMyNotificationPrefsAsync(int userId)
        {
            if (_prefs.TryGetValue(userId, out var p))
                return Task.FromResult(p);

            var defaults = new NotificationPreferencesDto();
            _prefs[userId] = defaults;
            return Task.FromResult(defaults);
        }

        public Task<NotificationPreferencesDto> UpdateMyNotificationPrefsAsync(int userId, NotificationPreferencesDto dto)
        {
            _prefs[userId] = dto;
            return Task.FromResult(dto);
        }

        public Task<bool> ContactAdminAsync(int userId, ContactAdminDto dto)
        {
            // ✅ Non-breaking stub:
            // You can later wire this to email, DB table, or admin inbox feature.
            // For now: just accept it and return success.
            return Task.FromResult(true);
        }
    }
}
