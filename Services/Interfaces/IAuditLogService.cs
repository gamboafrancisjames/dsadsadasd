using ApungLourdesWebApi.DTOs;

namespace ApungLourdesWebApi.Services.Interfaces
{
    public interface IAuditLogService
    {
        Task AddAsync(
            string module, string action, string entityType, int? entityId,
            int actorUserId, string actorName, string actorRole,
            string summary, string? details = null);

        Task<IEnumerable<AuditLogDto>> GetAsync(AuditLogQueryDto query);

        // ✅ SuperAdmin-only operation (controller enforces)
        Task<int> ClearAllAsync();
    }
}
