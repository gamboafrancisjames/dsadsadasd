using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [Route("api/user-settings")]
    [ApiController]
    public class UserSettingsController : ControllerBase
    {
        private readonly IUserService _service;

        public UserSettingsController(IUserService service)
        {
            _service = service;
        }

        private int? GetUserIdFromToken()
        {
            var userIdClaim =
                User.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
                User.FindFirst("sub")?.Value;

            return int.TryParse(userIdClaim, out int userId) ? userId : null;
        }

        // ✅ PROFILE
        [HttpGet("profile")]
        public async Task<ActionResult<UserProfileDto>> GetMyProfile()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized();

            var profile = await _service.GetMyProfileAsync(userId.Value);
            return profile == null ? NotFound() : Ok(profile);
        }

        [HttpPut("profile")]
        public async Task<ActionResult<UserProfileDto>> UpdateMyProfile(UpdateUserProfileDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized();

            var updated = await _service.UpdateMyProfileAsync(userId.Value, dto);
            return updated == null ? NotFound() : Ok(updated);
        }

        // ✅ PASSWORD
        [HttpPut("password")]
        public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized();

            var ok = await _service.ChangeMyPasswordAsync(userId.Value, dto);
            return ok ? Ok(new { message = "Password updated." }) : BadRequest(new { message = "Current password is incorrect." });
        }

        // ✅ NOTIFICATIONS
        [HttpGet("notifications")]
        public async Task<ActionResult<NotificationPreferencesDto>> GetMyNotifications()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized();

            return Ok(await _service.GetMyNotificationPrefsAsync(userId.Value));
        }

        [HttpPut("notifications")]
        public async Task<ActionResult<NotificationPreferencesDto>> UpdateMyNotifications(NotificationPreferencesDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized();

            return Ok(await _service.UpdateMyNotificationPrefsAsync(userId.Value, dto));
        }

        // ✅ CONTACT ADMIN
        [HttpPost("contact-admin")]
        public async Task<IActionResult> ContactAdmin(ContactAdminDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized();

            var ok = await _service.ContactAdminAsync(userId.Value, dto);
            return ok ? Ok(new { message = "Message sent to admin." }) : BadRequest(new { message = "Failed to send message." });
        }
    }
}
