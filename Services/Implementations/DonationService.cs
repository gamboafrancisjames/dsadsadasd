using ApungLourdesWebApi.DTOs;
using ApungLourdesWebApi.Models;
using ApungLourdesWebApi.Services.Interfaces;
using AutoMapper;
using Microsoft.EntityFrameworkCore;

namespace ApungLourdesWebApi.Services.Implementations
{
    public class DonationService : IDonationService
    {
        private readonly ApunglourdesDbContext _db;
        private readonly IMapper _mapper;

        public DonationService(ApunglourdesDbContext db, IMapper mapper)
        {
            _db = db;
            _mapper = mapper;
        }

        public async Task<IEnumerable<DonationDto>> GetAllAsync()
        {
            var donations = await _db.Donations
                .OrderByDescending(d => d.DonationDate ?? d.CreatedAt)
                .ToListAsync();

            return _mapper.Map<IEnumerable<DonationDto>>(donations);
        }

        public async Task<DonationDto?> GetByIdAsync(int id)
        {
            var donation = await _db.Donations.FirstOrDefaultAsync(d => d.DonationId == id);
            return donation == null ? null : _mapper.Map<DonationDto>(donation);
        }

        public async Task<DonationDto> AddAsync(int userId, CreateDonationDto dto)
        {
            if (dto == null) throw new ArgumentNullException(nameof(dto));
            if (dto.Amount <= 0) throw new ArgumentException("Amount must be greater than zero.");
            if (string.IsNullOrWhiteSpace(dto.DonationType))
                throw new ArgumentException("DonationType is required.");

            var type = dto.DonationType.Trim();

            // ✅ If DonationType == Other, require CustomDonationType
            if (type.Equals("Other", StringComparison.OrdinalIgnoreCase) &&
                string.IsNullOrWhiteSpace(dto.CustomDonationType))
            {
                throw new ArgumentException("CustomDonationType is required when DonationType is Other.");
            }

            var safeRefNo = string.IsNullOrWhiteSpace(dto.ReferenceNo)
                ? $"AUTO-{Guid.NewGuid():N}".ToUpper()
                : dto.ReferenceNo!.Trim();

            // ✅ DonationDate: important for correct month/week display
            DateTime? donationDate = null;
            if (dto.DonationDate.HasValue)
            {
                // treat as "date only" (00:00)
                donationDate = dto.DonationDate.Value.Date;
            }

            var donation = new Donation
            {
                UserId = userId,
                Amount = dto.Amount,
                DonationType = type, // ✅ keep fixed values
                CustomDonationType = string.IsNullOrWhiteSpace(dto.CustomDonationType) ? null : dto.CustomDonationType.Trim(),
                ReferenceNo = safeRefNo,
                Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? null : dto.Remarks.Trim(),

                DonationDate = donationDate,         // ✅ SAVED
                CreatedAt = DateTime.UtcNow,
                ModifiedAt = null,
                CreatedBy = userId,
                ModifiedBy = null
            };

            _db.Donations.Add(donation);
            await _db.SaveChangesAsync();

            // Transaction insert (unchanged behavior)
            var tx = new Transaction
            {
                DonationId = donation.DonationId,
                PaymentMethod = "GCash",
                ReferenceNo = safeRefNo,
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            _db.Transactions.Add(tx);
            await _db.SaveChangesAsync();

            return _mapper.Map<DonationDto>(donation);
        }

        public async Task<DonationDto?> UpdateAsync(int id, UpdateDonationDto dto, int? modifiedBy)
        {
            var donation = await _db.Donations.FirstOrDefaultAsync(d => d.DonationId == id);
            if (donation == null) return null;

            if (dto.Amount <= 0) throw new ArgumentException("Amount must be greater than zero.");

            // amount + remarks always safe
            donation.Amount = dto.Amount;
            donation.Remarks = string.IsNullOrWhiteSpace(dto.Remarks) ? donation.Remarks : dto.Remarks.Trim();

            // optional type updates (safe)
            if (!string.IsNullOrWhiteSpace(dto.DonationType))
            {
                var type = dto.DonationType.Trim();

                donation.DonationType = type;

                if (type.Equals("Other", StringComparison.OrdinalIgnoreCase))
                {
                    donation.CustomDonationType = string.IsNullOrWhiteSpace(dto.CustomDonationType)
                        ? donation.CustomDonationType
                        : dto.CustomDonationType.Trim();
                }
                else
                {
                    // if not Other, clear custom type
                    donation.CustomDonationType = null;
                }
            }

            // optional date update
            if (dto.DonationDate.HasValue)
                donation.DonationDate = dto.DonationDate.Value.Date;

            donation.ModifiedAt = DateTime.UtcNow;
            donation.ModifiedBy = modifiedBy;

            await _db.SaveChangesAsync();
            return _mapper.Map<DonationDto>(donation);
        }

        public async Task DeleteAsync(int id)
        {
            var donation = await _db.Donations.FirstOrDefaultAsync(d => d.DonationId == id);
            if (donation == null) return;

            var txs = await _db.Transactions.Where(t => t.DonationId == id).ToListAsync();
            _db.Transactions.RemoveRange(txs);

            _db.Donations.Remove(donation);
            await _db.SaveChangesAsync();
        }
    }
}
