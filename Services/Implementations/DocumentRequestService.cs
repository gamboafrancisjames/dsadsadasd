using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Repositories;
using ApungLourdesWebApi.Services.Interfaces;
using AutoMapper;
using Microsoft.EntityFrameworkCore;

namespace ApungLourdesWebApi.Services.Implementations
{
    public class DocumentRequestService : IDocumentRequestService
    {
        private readonly ApunglourdesDbContext _db;
        private readonly IRepository<Documentrequest> _repo;
        private readonly IMapper _mapper;

        // ✅ Allowed MySQL ENUM values (must match DB exactly)
        private static readonly HashSet<string> AllowedStatuses =
            new(StringComparer.OrdinalIgnoreCase)
            {
                "Pending",
                "ReadyForPickup",
                "Claimed",
                "Rejected",
                "Deleted"
            };

        public DocumentRequestService(
            ApunglourdesDbContext db,
            IRepository<Documentrequest> repo,
            IMapper mapper)
        {
            _db = db;
            _repo = repo;
            _mapper = mapper;
        }

        // Exclude Deleted
        public async Task<IEnumerable<DocumentRequestDto>> GetAllAsync()
        {
            var list = await _db.Documentrequests
                .Where(x => x.Status == null || x.Status != "Deleted")
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return _mapper.Map<IEnumerable<DocumentRequestDto>>(list);
        }

        public async Task<IEnumerable<DocumentRequestDto>> GetByUserIdAsync(int userId)
        {
            var list = await _db.Documentrequests
                .Where(x => x.UserId == userId && (x.Status == null || x.Status != "Deleted"))
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return _mapper.Map<IEnumerable<DocumentRequestDto>>(list);
        }

        public async Task<DocumentRequestDto?> GetByIdAsync(int id)
        {
            var entity = await _db.Documentrequests.FirstOrDefaultAsync(x => x.Id == id);
            return entity == null ? null : _mapper.Map<DocumentRequestDto>(entity);
        }

        public async Task<DocumentRequestDto> AddAsync(DocumentRequestDto dto)
        {
            var entity = _mapper.Map<Documentrequest>(dto);

            entity.Status = "Pending";
            entity.CreatedAt = DateTime.UtcNow;
            entity.ModifiedAt = DateTime.UtcNow;

            var added = await _repo.AddAsync(entity);
            return _mapper.Map<DocumentRequestDto>(added);
        }

        public async Task<DocumentRequestDto?> UpdateAsync(int id, DocumentRequestDto dto)
        {
            var entity = await _db.Documentrequests.FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return null;

            _mapper.Map(dto, entity);
            entity.ModifiedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            return _mapper.Map<DocumentRequestDto>(entity);
        }

        // ✅ HARDENED: normalize + validate so DB ENUM never crashes
        public async Task<DocumentRequestDto?> UpdateStatusAsync(int id, string status)
        {
            var entity = await _db.Documentrequests.FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return null;

            // cannot change Deleted back
            if (string.Equals(entity.Status, "Deleted", StringComparison.OrdinalIgnoreCase))
                return null;

            var normalized = NormalizeStatus(status);

            // invalid / null / empty -> reject (prevents 500)
            if (string.IsNullOrWhiteSpace(normalized))
                return null;

            if (!AllowedStatuses.Contains(normalized))
                return null;

            // ✅ assign exact casing used in DB enum list
            entity.Status = FixEnumCasing(normalized);
            entity.ModifiedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            return _mapper.Map<DocumentRequestDto>(entity);
        }

        // Soft delete (Status=Deleted)
        public async Task DeleteAsync(int id)
        {
            var entity = await _db.Documentrequests.FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return;

            // already deleted -> do nothing (avoid errors)
            if (string.Equals(entity.Status, "Deleted", StringComparison.OrdinalIgnoreCase))
                return;

            entity.Status = "Deleted";
            entity.ModifiedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
        }

        private static string NormalizeStatus(string? raw)
        {
            var s = (raw ?? "").Trim();

            if (string.IsNullOrWhiteSpace(s))
                return "";

            // allow variations
            var low = s.ToLowerInvariant();

            if (low == "ready" || low == "ready_for_pickup" || low == "readyforpickup")
                return "ReadyForPickup";

            if (low == "pending") return "Pending";
            if (low == "claimed") return "Claimed";
            if (low == "rejected") return "Rejected";
            if (low == "deleted") return "Deleted";

            // if someone sends "Ready For Pickup"
            if (low.Replace(" ", "") == "readyforpickup")
                return "ReadyForPickup";

            // fallback: keep original, but will still be validated
            return s;
        }

        private static string FixEnumCasing(string s)
        {
            // DB enum list uses these exact spellings
            if (s.Equals("pending", StringComparison.OrdinalIgnoreCase)) return "Pending";
            if (s.Equals("readyforpickup", StringComparison.OrdinalIgnoreCase)) return "ReadyForPickup";
            if (s.Equals("claimed", StringComparison.OrdinalIgnoreCase)) return "Claimed";
            if (s.Equals("rejected", StringComparison.OrdinalIgnoreCase)) return "Rejected";
            if (s.Equals("deleted", StringComparison.OrdinalIgnoreCase)) return "Deleted";
            return s;
        }
    }
}
