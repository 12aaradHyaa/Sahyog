using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.ReferenceData;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Resources;

/// <summary>
/// Give Help (my listings) and Find Help (search).
/// Also applies the contact privacy rules: phone numbers and addresses are only
/// included in the response for logged-in members.
/// </summary>
public class ResourceService(AppDbContext db, CurrentUser currentUser, LocationValidator locations, TimeProvider clock)
{
    // ---------- Find Help ----------

    /// <summary>Search active listings, newest first. Every filter is optional.</summary>
    public async Task<PagedResult<ResourceDto>> SearchAsync(ResourceSearchQuery filters, CancellationToken ct)
    {
        // Only listings that are active, still have quantity, and belong to members allowed to take part.
        var query = ListingsWithDetails().Where(r =>
            r.IsActive &&
            r.QuantityAvailable > 0 &&
            !r.Owner.IsBlocked &&
            (r.Owner.AccountType == AccountType.Individual || r.Owner.OrganisationStatus == OrganisationStatus.Verified));

        if (!string.IsNullOrWhiteSpace(filters.Search))
        {
            var text = filters.Search.Trim();
            query = query.Where(r => r.Title.Contains(text) || r.Description.Contains(text));
        }

        if (filters.CategoryId > 0)
            query = query.Where(r => r.CategoryId == filters.CategoryId);

        // Location filters use the listing's own pickup location (never the giver's profile).
        // State and district both apply, so a district from another state finds nothing.
        if (filters.StateId > 0)
            query = query.Where(r => r.StateId == filters.StateId);
        if (filters.DistrictId > 0)
            query = query.Where(r => r.DistrictId == filters.DistrictId);

        // PIN search is an exact match: 226024 does not include 226016, even in the same district.
        // (The query class refuses a PIN together with a state or district.)
        if (!string.IsNullOrWhiteSpace(filters.PinCode))
            query = query.Where(r => r.PinCode == filters.PinCode);

        var page = await query
            .OrderByDescending(r => r.CreatedAt)
            .ToPagedAsync(filters.Page, filters.PageSize, ct);

        var canSeeContacts = await currentUser.CanSeeContactDetailsAsync(ct);
        var items = page.Items.Select(r => ToDto(r, canSeeContacts)).ToList();
        return new PagedResult<ResourceDto>(items, page.Page, page.PageSize, page.TotalCount);
    }

    /// <summary>One listing (details page).</summary>
    public async Task<ResourceDto> GetAsync(int id, CancellationToken ct)
    {
        var resource = await ListingsWithDetails().FirstOrDefaultAsync(r => r.Id == id, ct)
                       ?? throw new NotFoundException("This item could not be found.");

        // Hidden listings (closed, or owner blocked / not verified) are only visible to the owner and admins.
        var isOwner = resource.OwnerId == currentUser.Id;
        var isVisibleToEveryone = resource.IsActive && resource.Owner.CanParticipate;
        if (!isVisibleToEveryone && !isOwner && !currentUser.IsAdmin)
            throw new NotFoundException("This item is no longer available.");

        var dto = ToDto(resource, await currentUser.CanSeeContactDetailsAsync(ct));

        if (isOwner)
        {
            // The owner sees how many requests are waiting for their reply.
            var pending = await db.Requests.CountAsync(x => x.ResourceId == id && x.Status == RequestStatus.Pending, ct);
            return dto with { PendingRequestCount = pending };
        }

        if (currentUser.Id is not null)
        {
            // A member who already asked for this item gets a link to their request instead of the "Ask" button.
            // Same three statuses as RequestStatusExtensions.IsOpen(), written out so EF Core can turn them into SQL.
            var myOpenRequestId = await db.Requests
                .Where(x => x.ResourceId == id && x.RequesterId == currentUser.Id &&
                            (x.Status == RequestStatus.Pending || x.Status == RequestStatus.Approved || x.Status == RequestStatus.HandedOver))
                .Select(x => (int?)x.Id)
                .FirstOrDefaultAsync(ct);
            return dto with { MyOpenRequestId = myOpenRequestId };
        }

        return dto;
    }

    // ---------- Give Help ----------

    /// <summary>The logged-in user's own listings, active ones first.</summary>
    public async Task<IReadOnlyList<ResourceDto>> GetMineAsync(CancellationToken ct)
    {
        var me = await currentUser.GetAsync(ct);

        var myListings = await ListingsWithDetails()
            .Where(r => r.OwnerId == me.Id)
            .OrderByDescending(r => r.IsActive).ThenByDescending(r => r.UpdatedAt)
            .ToListAsync(ct);

        // Count waiting requests per listing in one query: { resourceId: count }.
        var pendingCounts = await db.Requests
            .Where(x => x.Resource.OwnerId == me.Id && x.Status == RequestStatus.Pending)
            .GroupBy(x => x.ResourceId)
            .Select(g => new { ResourceId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ResourceId, x => x.Count, ct);

        return myListings
            .Select(r => ToDto(r, canSeeContacts: true) with { PendingRequestCount = pendingCounts.GetValueOrDefault(r.Id) })
            .ToList();
    }

    public async Task<ResourceDto> CreateAsync(SaveResourceRequest form, CancellationToken ct)
    {
        // Only members allowed to take part (not blocked, organisations verified) can list items.
        var me = await currentUser.GetParticipantAsync(ct);
        if (form.Quantity < 1) throw new BusinessRuleException("Please enter how many you have (at least 1).");
        await ValidateAsync(form, ct);

        var now = clock.GetUtcNow().UtcDateTime;
        var resource = new Resource { OwnerId = me.Id, CreatedAt = now, IsActive = true };
        CopyFormToResource(form, resource, now);

        // Save the new listing in the database
        db.Resources.Add(resource);
        await db.SaveChangesAsync(ct);
        return await GetAsync(resource.Id, ct);
    }

    public async Task<ResourceDto> UpdateAsync(int id, SaveResourceRequest form, CancellationToken ct)
    {
        await currentUser.GetParticipantAsync(ct);
        var resource = await GetOwnListingAsync(id, ct);
        await ValidateAsync(form, ct);

        // Optimistic concurrency: the form says which version of the listing it was filled from.
        // If a request was approved meanwhile, the quantity in the form is out of date, so refuse.
        // Version is the listing's RowVersion as Base64 text (ToDto creates it). If the client sends
        // no version, this check is skipped and the edit simply overwrites the listing; our Angular
        // form always sends it.
        if (form.Version is not null)
        {
            // A rowversion is 8 bytes; 16 is just a buffer big enough for any valid value.
            var expected = new byte[16];
            if (!Convert.TryFromBase64String(form.Version, expected, out var length) ||
                !resource.RowVersion.AsSpan().SequenceEqual(expected.AsSpan(0, length)))
            {
                throw new BusinessRuleException(
                    "This item changed while you were editing (for example, a request was approved). " +
                    "Please check the latest quantity and save again.", isConflict: true);
            }
            // A change in the moment between this check and the save is still caught:
            // RowVersion is a concurrency token, so SaveChanges fails with 409 if the row changed.
        }

        CopyFormToResource(form, resource, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>Owner stops showing a listing. Requests still waiting for a reply are rejected automatically.</summary>
    public async Task<ResourceDto> DeactivateAsync(int id, CancellationToken ct)
    {
        // GetAsync, not GetParticipantAsync: an organisation that is waiting or was rejected may
        // still close its own listings (taking things down is always allowed; putting up is not).
        await currentUser.GetAsync(ct);
        var resource = await GetOwnListingAsync(id, ct);
        await CloseListingAsync(resource, adminNote: null, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ResourceDto> ActivateAsync(int id, CancellationToken ct)
    {
        await currentUser.GetParticipantAsync(ct);
        var resource = await GetOwnListingAsync(id, ct);

        // A listing hidden by an admin cannot be shown again by its owner.
        if (resource.DeactivationNote is not null)
            throw new BusinessRuleException(
                "This item was hidden by the Sahyog team and cannot be shown again. Reason: " + resource.DeactivationNote);

        resource.IsActive = true;
        resource.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Marks a listing inactive and rejects its pending requests (approved ones carry on).
    /// Used by the owner (adminNote = null) and by admins (adminNote = reason).
    /// The caller saves the changes.
    /// </summary>
    public async Task CloseListingAsync(Resource resource, string? adminNote, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        resource.IsActive = false;
        resource.UpdatedAt = now;
        if (adminNote is not null) resource.DeactivationNote = adminNote;

        var pendingRequests = await db.Requests
            .Include(r => r.History)
            .Where(r => r.ResourceId == resource.Id && r.Status == RequestStatus.Pending)
            .ToListAsync(ct);

        foreach (var request in pendingRequests)
            request.TryRejectBecauseListingClosed(now);
    }

    // ---------- helpers ----------

    /// <summary>Listings with everything needed to build a ResourceDto (owner, category, state, district).</summary>
    private IQueryable<Resource> ListingsWithDetails() =>
        db.Resources
            .Include(r => r.Owner)
            .Include(r => r.Category)
            .Include(r => r.State)
            .Include(r => r.District);

    private async Task<Resource> GetOwnListingAsync(int id, CancellationToken ct)
    {
        var resource = await db.Resources.FirstOrDefaultAsync(r => r.Id == id, ct)
                       ?? throw new NotFoundException("This item could not be found.");
        if (resource.OwnerId != currentUser.Id)
            throw new ForbiddenException("Only the person who listed this item can change it.");
        return resource;
    }

    private async Task ValidateAsync(SaveResourceRequest form, CancellationToken ct)
    {
        var categoryExists = await db.Categories.AnyAsync(c => c.Id == form.CategoryId, ct);
        if (!categoryExists) throw new BusinessRuleException("Please choose what kind of item this is.");
        await locations.EnsureValidAsync(form.StateId, form.DistrictId, ct);
    }

    private static void CopyFormToResource(SaveResourceRequest form, Resource resource, DateTime now)
    {
        resource.CategoryId = form.CategoryId;
        resource.Title = form.Title.Trim();
        resource.Description = form.Description?.Trim() ?? "";
        resource.QuantityAvailable = form.Quantity;
        resource.Unit = form.Unit.Trim();
        resource.StateId = form.StateId;
        resource.DistrictId = form.DistrictId;
        resource.Area = form.Area.Trim();
        resource.PinCode = form.PinCode.Trim();
        resource.AddressLine = string.IsNullOrWhiteSpace(form.AddressLine) ? null : form.AddressLine.Trim();
        resource.UpdatedAt = now;
    }

    /// <summary>
    /// Builds the response for one listing and applies the privacy rules:
    ///  - Phone number: only for logged-in members (and the owner).
    ///  - Full address: only for logged-in members, and only if the giver is an organisation
    ///    or an individual who chose to share it.
    /// </summary>
    private ResourceDto ToDto(Resource r, bool canSeeContacts)
    {
        var owner = r.Owner;
        var isMine = r.OwnerId == currentUser.Id;
        var showContacts = isMine || canSeeContacts;
        var isOrganisation = owner.AccountType == AccountType.Organisation;

        string? phone = null;
        string? address = null;
        if (showContacts)
        {
            phone = owner.PhoneNumber;
            if (isMine || owner.IsAddressPublic)
                address = r.AddressLine ?? owner.AddressLine; // the listing's own address, else the profile address
        }

        var provider = new ProviderDto(
            DisplayName: owner.DisplayName,
            IsOrganisation: isOrganisation,
            IsVerified: isOrganisation && owner.OrganisationStatus == OrganisationStatus.Verified,
            Phone: phone,
            AddressLine: address);

        // The admin's reason for hiding a listing is only shown to the owner and admins.
        var deactivationNote = isMine || currentUser.IsAdmin ? r.DeactivationNote : null;

        return new ResourceDto(
            r.Id, r.Title, r.Description,
            r.CategoryId, r.Category.Name, r.Category.Icon,
            r.QuantityAvailable, r.Unit,
            r.StateId, r.State.Name, r.DistrictId, r.District.Name, r.Area, r.PinCode,
            r.IsActive, deactivationNote, r.CreatedAt, r.UpdatedAt,
            provider,
            IsMine: isMine,
            ContactHidden: !showContacts,
            PendingRequestCount: null,
            MyOpenRequestId: null,
            Version: Convert.ToBase64String(r.RowVersion));
    }
}
