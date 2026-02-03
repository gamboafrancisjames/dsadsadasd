using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text.Json;

namespace ApungLourdesWebApi.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DocumentRequestController : ControllerBase
    {
        private readonly IDocumentRequestService _service;

        public DocumentRequestController(IDocumentRequestService service)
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

        private bool IsAdmin()
        {
            // Works with either Role claim or "role" claim
            var role =
                User.FindFirst(ClaimTypes.Role)?.Value ??
                User.FindFirst("role")?.Value ??
                "";

            return role.Equals("Admin", StringComparison.OrdinalIgnoreCase)
                || role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
        }

        // GET: api/DocumentRequest
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (!IsAdmin()) return Forbid();
            return Ok(await _service.GetAllAsync());
        }

        // GET: api/DocumentRequest/my
        [HttpGet("my")]
        public async Task<IActionResult> GetMy()
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            return Ok(await _service.GetByUserIdAsync(userId.Value));
        }

        // GET: api/DocumentRequest/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var dto = await _service.GetByIdAsync(id);
            return dto == null ? NotFound() : Ok(dto);
        }

        // POST: api/DocumentRequest
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] DocumentRequestDto dto)
        {
            var userId = GetUserIdFromToken();
            if (userId == null) return Unauthorized("Invalid user token.");

            // Don’t break existing wires: only set userId if not provided
            if (dto.UserId == null || dto.UserId == 0)
                dto.UserId = userId.Value;

            var created = await _service.AddAsync(dto);
            return Ok(created);
        }

        // PUT: api/DocumentRequest/{id}
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] DocumentRequestDto dto)
        {
            var updated = await _service.UpdateAsync(id, dto);
            return updated == null ? NotFound() : Ok(updated);
        }

        // ✅ PUT: api/DocumentRequest/{id}/status
        // Accepts either:
        //   "Claimed"
        // OR
        //   { "status": "Claimed" }
        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] JsonElement body)
        {
            if (!IsAdmin()) return Forbid();

            string? status = null;

            // Body could be a string: "Claimed"
            if (body.ValueKind == JsonValueKind.String)
            {
                status = body.GetString();
            }
            // Or an object: { status: "Claimed" }
            else if (body.ValueKind == JsonValueKind.Object)
            {
                if (body.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.String)
                    status = s.GetString();
            }

            var updated = await _service.UpdateStatusAsync(id, status ?? "");

            if (updated == null)
                return BadRequest(new { message = "Invalid status, record not found, or record already Deleted." });

            return Ok(updated);
        }

        // DELETE: api/DocumentRequest/{id}
        // Soft delete (Status = Deleted)
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!IsAdmin()) return Forbid();

            await _service.DeleteAsync(id);
            return NoContent();
        }
    }
}
