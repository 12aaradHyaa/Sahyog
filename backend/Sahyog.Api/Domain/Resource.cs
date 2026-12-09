namespace Sahyog.Api.Domain;

/// <summary>
/// A listing: something a member or organisation is offering (Give Help).
/// <see cref="QuantityAvailable"/> is what can still be requested. It goes down when a
/// request is approved (the quantity is reserved) and back up if that request is
/// cancelled before handover.
/// </summary>
public class Resource
{
    public int Id { get; set; }

    public string OwnerId { get; set; } = "";
    public AppUser Owner { get; set; } = null!;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    public string Title { get; set; } = "";
    public string Description { get; set; } = "";

    public int QuantityAvailable { get; set; }

    /// <summary>Free text such as "packets", "kg", "pieces".</summary>
    public string Unit { get; set; } = "";

    public int StateId { get; set; }
    public State State { get; set; } = null!;
    public int DistrictId { get; set; }
    public District District { get; set; } = null!;
    public string Area { get; set; } = "";
    public string PinCode { get; set; } = "";

    /// <summary>Full pickup address. Visibility follows the owner's <see cref="AppUser.IsAddressPublic"/>.</summary>
    public string? AddressLine { get; set; }

    /// <summary>Reserved for a future map feature; not used in Version 1.</summary>
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Set when an admin hid the listing (e.g. it looked suspicious).</summary>
    public string? DeactivationNote { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// SQL Server rowversion: the database changes this value automatically every time the row is
    /// saved. EF Core adds "WHERE RowVersion = (value we loaded)" to each UPDATE; if someone saved the
    /// row in between, no row matches and EF Core throws DbUpdateConcurrencyException (shown as 409).
    /// This stops two approvals from reserving the same quantity at once, and an old edit form from
    /// overwriting a newer quantity. It protects the Resources row only, not the Requests rows.
    /// </summary>
    public byte[] RowVersion { get; set; } = [];

    public void Reserve(int quantity)
    {
        if (!IsActive)
            throw new BusinessRuleException("This item is no longer available.");
        if (quantity > QuantityAvailable)
            throw new BusinessRuleException(
                $"Only {QuantityAvailable} {Unit} left, so this request cannot be approved.", isConflict: true);
        QuantityAvailable -= quantity;
    }

    public void Release(int quantity) => QuantityAvailable += quantity;
}
