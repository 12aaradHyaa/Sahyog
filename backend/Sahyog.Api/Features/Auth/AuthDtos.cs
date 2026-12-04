using System.ComponentModel.DataAnnotations;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Features.Auth;

/// <summary>Validation patterns shared by several forms.</summary>
public static class ValidationPatterns
{
    /// <summary>Indian PIN code: 6 digits, not starting with 0.</summary>
    public const string PinCode = @"^[1-9][0-9]{5}$";
    public const string PinCodeMessage = "Please enter a 6-digit PIN code.";
}

/// <summary>Location + address fields shared by registration and profile update.</summary>
public abstract class ProfileFieldsBase : IValidatableObject
{
    [Required(ErrorMessage = "Please enter your name.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Please enter your name (2 to 100 letters).")]
    public string FullName { get; set; } = "";

    [EmailAddress(ErrorMessage = "Please enter a valid email address, or leave it empty.")]
    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(150, ErrorMessage = "Organisation name is too long.")]
    public string? OrganisationName { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please choose your state.")]
    public int StateId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please choose your district.")]
    public int DistrictId { get; set; }

    [Required(ErrorMessage = "Please enter your area or locality.")]
    [StringLength(100, ErrorMessage = "Area is too long.")]
    public string Area { get; set; } = "";

    [Required(ErrorMessage = ValidationPatterns.PinCodeMessage)]
    [RegularExpression(ValidationPatterns.PinCode, ErrorMessage = ValidationPatterns.PinCodeMessage)]
    public string PinCode { get; set; } = "";

    [StringLength(250, ErrorMessage = "Address is too long.")]
    public string? AddressLine { get; set; }

    public bool ShowFullAddress { get; set; }

    /// <summary>Organisations must give their name and full address.</summary>
    protected abstract bool IsOrganisation { get; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsOrganisation) yield break;
        if (string.IsNullOrWhiteSpace(OrganisationName))
            yield return new ValidationResult("Please enter your organisation's name.", [nameof(OrganisationName)]);
        if (string.IsNullOrWhiteSpace(AddressLine))
            yield return new ValidationResult("Organisations must enter their full address.", [nameof(AddressLine)]);
    }
}

/// <summary>Checks that a field holds a valid Indian mobile number (any common format).</summary>
public class IndianMobileAttribute : ValidationAttribute
{
    public IndianMobileAttribute() : base("Please enter a valid 10-digit mobile number.") { }

    // Empty values are left to [Required]; anything else must be a real mobile number.
    public override bool IsValid(object? value) =>
        value is null || value is string { Length: 0 } || PhoneNumber.TryNormalize(value as string, out _);
}

public class RegisterRequest : ProfileFieldsBase
{
    [Required(ErrorMessage = "Please enter your mobile number.")]
    [IndianMobile]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Please choose a password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must have at least 8 characters.")]
    public string Password { get; set; } = "";

    [EnumDataType(typeof(AccountType), ErrorMessage = "Please choose Individual or Organisation.")]
    public AccountType AccountType { get; set; } = AccountType.Individual;

    protected override bool IsOrganisation => AccountType == AccountType.Organisation;
}

/// <summary>
/// Profile update. Account type and phone number cannot be changed here
/// (phone is the login name; changing it needs OTP verification in a future version).
/// </summary>
public class UpdateProfileRequest : ProfileFieldsBase
{
    // The account type is not sent by the client, so AuthService checks the organisation rules.
    protected override bool IsOrganisation => false;
}

public class LoginRequest
{
    [Required(ErrorMessage = "Please enter your mobile number.")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Please enter your password.")]
    public string Password { get; set; } = "";
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Please enter your current password.")]
    public string CurrentPassword { get; set; } = "";

    [Required(ErrorMessage = "Please choose a new password.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must have at least 8 characters.")]
    public string NewPassword { get; set; } = "";
}

public record ProfileDto(
    string Id,
    string FullName,
    string DisplayName,
    string Phone,
    string? Email,
    AccountType AccountType,
    string? OrganisationName,
    OrganisationStatus OrganisationStatus,
    string? OrganisationReviewNote,
    int StateId,
    string StateName,
    int DistrictId,
    string DistrictName,
    string Area,
    string PinCode,
    string? AddressLine,
    bool ShowFullAddress,
    bool IsAdmin,
    bool CanParticipate,
    DateTime CreatedAt);

public record AuthResponse(string Token, DateTime ExpiresAt, ProfileDto User);
