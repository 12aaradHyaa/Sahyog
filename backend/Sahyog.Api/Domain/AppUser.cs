using Microsoft.AspNetCore.Identity;

namespace Sahyog.Api.Domain;

/// <summary>
/// A Sahyog account. Extends ASP.NET Core Identity's user (which already handles the
/// password hash, lockout, email and phone fields).
/// UserName and PhoneNumber both hold the normalised phone number (+91XXXXXXXXXX).
/// PhoneNumberConfirmed / EmailConfirmed stay false in Version 1; they are ready for
/// future SMS OTP and email password reset.
/// </summary>
public class AppUser : IdentityUser
{
    public string FullName { get; set; } = "";

    public AccountType AccountType { get; set; }

    /// <summary>Only for organisation accounts.</summary>
    public string? OrganisationName { get; set; }

    public OrganisationStatus OrganisationStatus { get; set; } = OrganisationStatus.NotApplicable;

    /// <summary>Why an admin rejected the organisation, shown to its owner.</summary>
    public string? OrganisationReviewNote { get; set; }

    public int StateId { get; set; }
    public State State { get; set; } = null!;

    public int DistrictId { get; set; }
    public District District { get; set; } = null!;

    public string Area { get; set; } = "";
    public string PinCode { get; set; } = "";

    /// <summary>Full street address. Required for organisations, optional for individuals.</summary>
    public string? AddressLine { get; set; }

    /// <summary>
    /// Individuals choose whether logged-in members may see their full address.
    /// Organisations' addresses are always shown to logged-in members.
    /// </summary>
    public bool ShowFullAddress { get; set; }

    public bool IsBlocked { get; set; }
    public string? BlockedReason { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Display name: the organisation's name for organisations, otherwise the person's name.</summary>
    public string DisplayName => AccountType == AccountType.Organisation && !string.IsNullOrWhiteSpace(OrganisationName)
        ? OrganisationName!
        : FullName;

    /// <summary>
    /// May this account give and ask for help? Blocked users never can;
    /// organisations only after an admin verifies them.
    /// </summary>
    public bool CanParticipate =>
        !IsBlocked && (AccountType == AccountType.Individual || OrganisationStatus == OrganisationStatus.Verified);

    /// <summary>Is this user's full address visible to other logged-in members?</summary>
    public bool IsAddressPublic => AccountType == AccountType.Organisation || ShowFullAddress;
}
