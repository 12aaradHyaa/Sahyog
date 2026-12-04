using System.ComponentModel.DataAnnotations;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Features.Admin;

// Request and response shapes used by the admin API (AdminController).

public record AdminSummaryDto(
    int OrganisationsWaiting,
    int RequestsNeedingReview,
    int OpenRequests,
    int ActiveListings,
    int Members,
    int CompletedRequests);

public record AdminUserDto(
    string Id,
    string FullName,
    string DisplayName,
    string Phone,
    string? Email,
    AccountType AccountType,
    string? OrganisationName,
    OrganisationStatus OrganisationStatus,
    string? OrganisationReviewNote,
    string StateName,
    string DistrictName,
    string Area,
    string PinCode,
    string? AddressLine,
    bool IsAdmin,
    bool IsBlocked,
    string? BlockedReason,
    DateTime CreatedAt);

public class AdminNote
{
    [StringLength(500, ErrorMessage = "Note is too long (500 letters at most).")]
    public string? Note { get; set; }
}

public class ResetPasswordRequest
{
    [Required(ErrorMessage = "Please enter a new password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must have at least 8 characters.")]
    public string NewPassword { get; set; } = "";
}

public class ResolveRequestBody
{
    /// <summary>true = the item was received (Completed); false = Closed - not received.</summary>
    public bool ItemWasReceived { get; set; }

    [StringLength(500)]
    public string? Note { get; set; }
}
