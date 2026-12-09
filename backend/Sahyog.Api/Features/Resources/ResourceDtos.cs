using System.ComponentModel.DataAnnotations;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Auth;

namespace Sahyog.Api.Features.Resources;

/// <summary>Create or edit a listing (Give Help form).</summary>
public class SaveResourceRequest
{
    [Range(1, int.MaxValue, ErrorMessage = "Please choose what kind of item this is.")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Please write what you are giving.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Item name must be 3 to 100 letters.")]
    public string Title { get; set; } = "";

    [StringLength(1000, ErrorMessage = "Description is too long (1000 letters at most).")]
    public string? Description { get; set; }

    [Range(0, ResourceRequest.MaxQuantity, ErrorMessage = "Please enter how many you have (0 to 10000).")]
    public int Quantity { get; set; }

    [Required(ErrorMessage = "Please enter a unit, for example: packets, kg, pieces.")]
    [StringLength(30, ErrorMessage = "Unit is too long.")]
    public string Unit { get; set; } = "";

    [Range(1, int.MaxValue, ErrorMessage = "Please choose the state.")]
    public int StateId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Please choose the district.")]
    public int DistrictId { get; set; }

    [Required(ErrorMessage = "Please enter the area or locality.")]
    [StringLength(100)]
    public string Area { get; set; } = "";

    [Required(ErrorMessage = ValidationPatterns.PinCodeMessage)]
    [RegularExpression(ValidationPatterns.PinCode, ErrorMessage = ValidationPatterns.PinCodeMessage)]
    public string PinCode { get; set; } = "";

    [StringLength(250)]
    public string? AddressLine { get; set; }

    /// <summary>
    /// Only when editing: the <c>version</c> of the listing the form was filled from.
    /// If the listing changed since then (for example a request was approved and its quantity
    /// reserved), the save is refused so the giver does not overwrite the new quantity.
    /// </summary>
    [StringLength(100)]
    public string? Version { get; set; }
}

/// <summary>
/// Find Help filters. All optional. A place is chosen EITHER by PIN code OR by state/district:
/// sending both is refused, so a PIN is never quietly mixed with an unrelated state or district.
/// All location filters use the listing's own location, never the giver's profile.
/// </summary>
public class ResourceSearchQuery : IValidatableObject
{
    [StringLength(100)]
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public int? StateId { get; set; }
    public int? DistrictId { get; set; }

    [RegularExpression(ValidationPatterns.PinCode, ErrorMessage = ValidationPatterns.PinCodeMessage)]
    public string? PinCode { get; set; }

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(PinCode) && (StateId > 0 || DistrictId > 0))
            yield return new ValidationResult("Search by PIN code or by state and district, not both.", [nameof(PinCode)]);
    }
}

public record ProviderDto(
    string DisplayName,
    bool IsOrganisation,
    bool IsVerified,
    /// <summary>Only for logged-in members (null otherwise).</summary>
    string? Phone,
    /// <summary>Only for logged-in members, and only if the giver shares it.</summary>
    string? AddressLine);

public record ResourceDto(
    int Id,
    string Title,
    string Description,
    int CategoryId,
    string CategoryName,
    string CategoryIcon,
    int QuantityAvailable,
    string Unit,
    int StateId,
    string StateName,
    int DistrictId,
    string DistrictName,
    string Area,
    string PinCode,
    bool IsActive,
    string? DeactivationNote,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    ProviderDto Provider,
    bool IsMine,
    /// <summary>True when contact details were hidden because the viewer is not logged in / not allowed.</summary>
    bool ContactHidden,
    /// <summary>For the owner: requests waiting for a reply.</summary>
    int? PendingRequestCount,
    /// <summary>For a logged-in member: their open request on this listing, if any.</summary>
    int? MyOpenRequestId,
    /// <summary>Changes every time the listing is saved (SQL Server rowversion). Sent back when editing.</summary>
    string Version);
