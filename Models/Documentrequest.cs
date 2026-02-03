using System;
using System.Collections.Generic;

namespace ApungLourdesWebApi.Models;

public partial class Documentrequest
{
    public int Id { get; set; }

    public string DocumentType { get; set; } = null!;

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public DateOnly? DateOfBirth { get; set; }

    public string ContactPhone { get; set; } = null!;

    public string EmailAddress { get; set; } = null!;

    public string? PurposeOfRequest { get; set; }

    public string? NumberOfCopies { get; set; }

    public string? ChildName { get; set; }

    public DateOnly? DocumentDate { get; set; }

    public string? GroomsFullName { get; set; }

    public string? BridesFullName { get; set; }

    public string? Address { get; set; }

    public string? FullNameDeceased { get; set; }

    public string? RelationRequestor { get; set; }

    // ✅ NEW payment fields (must match DB columns)
    public string? PaymentMethod { get; set; } = "Cash"; // Cash | GCash
    public string? GcashReferenceNumber { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ModifiedAt { get; set; }

    public string CreatedBy { get; set; } = null!;

    public string? ModifiedBy { get; set; }

    public string Status { get; set; } = "Pending";

    public int? UserId { get; set; } // ✅ allow existing rows
}
