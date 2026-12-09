using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Requests;

/// <summary>
/// Asking for items and moving requests through their life cycle.
/// The status rules themselves live in <see cref="ResourceRequest"/>; this class checks
/// *who* may act, loads/saves data and applies the contact privacy rules.
/// </summary>
public class RequestService(AppDbContext db, CurrentUser currentUser, TimeProvider clock)
{
    /// <summary>Stops one member from flooding givers with requests.</summary>
    public const int MaxPendingRequestsPerMember = 5;

    // The "In progress" tab (filter=Open) of My Requests and incoming requests: everything not finished yet.
    // Wider than RequestStatusExtensions.IsOpen() (the one-request-per-listing rule): Disputed and
    // Unconfirmed are included because they still wait for an admin decision.
    private static readonly RequestStatus[] OpenStatuses =
        [RequestStatus.Pending, RequestStatus.Approved, RequestStatus.HandedOver, RequestStatus.Disputed, RequestStatus.Unconfirmed];

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    // ---------- Create ----------

    public async Task<RequestDto> CreateAsync(CreateRequestRequest req, CancellationToken ct)
    {
        // Only members allowed to take part can ask (not blocked, organisations verified)
        var me = await currentUser.GetParticipantAsync(ct);

        // Load the listing together with its owner
        var resource = await db.Resources.Include(r => r.Owner).FirstOrDefaultAsync(r => r.Id == req.ResourceId, ct);
        if (resource is null || !resource.Owner.CanParticipate)
            throw new NotFoundException("This item could not be found.");

        // One open request per member per listing (the database has a unique index for this too).
        // The statuses are written out because EF Core cannot translate IsOpen() into SQL (see Enums.cs).
        var alreadyOpen = await db.Requests.AnyAsync(r => r.ResourceId == resource.Id && r.RequesterId == me.Id &&
            (r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved || r.Status == RequestStatus.HandedOver), ct);
        if (alreadyOpen)
            throw new BusinessRuleException("You have already asked for this item. Please check My Requests.", isConflict: true);

        // Stop one member from sending too many requests at once
        var pendingCount = await db.Requests.CountAsync(r => r.RequesterId == me.Id && r.Status == RequestStatus.Pending, ct);
        if (pendingCount >= MaxPendingRequestsPerMember)
            throw new BusinessRuleException(
                $"You already have {MaxPendingRequestsPerMember} requests waiting for a reply. " +
                "Please wait for an answer or cancel one before asking again.");

        // The domain class checks quantity / own item and writes the first history entry
        var request = ResourceRequest.Create(resource, me.Id, req.Quantity, req.Message, Now);

        // Save the new request in the database
        db.Requests.Add(request);
        await db.SaveChangesAsync(ct);
        return await GetAsync(request.Id, ct);
    }

    // ---------- Read ----------

    /// <summary>Requests I made (My Requests).</summary>
    public async Task<PagedResult<RequestDto>> ListMineAsync(RequestListFilter filter, int page, int pageSize, CancellationToken ct)
    {
        var me = await currentUser.GetAsync(ct);
        return await ListAsync(WithDetails().Where(r => r.RequesterId == me.Id), filter, page, pageSize, me.Id, ct);
    }

    /// <summary>Requests other people made for my listings (Give Help -> requests).</summary>
    public async Task<PagedResult<RequestDto>> ListIncomingAsync(RequestListFilter filter, int? resourceId, int page, int pageSize, CancellationToken ct)
    {
        var me = await currentUser.GetAsync(ct);
        var query = WithDetails().Where(r => r.Resource.OwnerId == me.Id);
        if (resourceId is > 0) query = query.Where(r => r.ResourceId == resourceId);
        return await ListAsync(query, filter, page, pageSize, me.Id, ct);
    }

    /// <summary>Admin view of all requests, optionally by status.</summary>
    public async Task<PagedResult<RequestDto>> ListAllAsync(RequestStatus? status, bool needsReview, int page, int pageSize, CancellationToken ct)
    {
        var me = await currentUser.GetAsync(ct);
        EnsureAdmin();
        var query = WithDetails();
        if (status is not null) query = query.Where(r => r.Status == status);
        if (needsReview) query = query.Where(r => r.Status == RequestStatus.Disputed || r.Status == RequestStatus.Unconfirmed);
        return await ListAsync(query, RequestListFilter.All, page, pageSize, me.Id, ct);
    }

    public async Task<RequestDto> GetAsync(int id, CancellationToken ct)
    {
        var me = await currentUser.GetAsync(ct);
        var request = await WithDetails()
                          .Include(r => r.History)
                          .AsSplitQuery()
                          .FirstOrDefaultAsync(r => r.Id == id, ct)
                      ?? throw new NotFoundException("This request could not be found.");
        EnsureCanView(request, me.Id);
        return ToDto(request, me.Id, includeHistory: true);
    }

    // ---------- Provider actions ----------
    // How these one-line methods work: "(r, me) => r.Approve(me, Now)" is a lambda, a small unnamed
    // function. It is handed to ActAsProviderAsync, which loads the request, checks the caller is the
    // giver and only then calls the lambda with the loaded request (r) and the caller's id (me).
    // So each action only says WHAT to do; the shared helper does the loading, checking and saving.

    public Task<RequestDto> ApproveAsync(int id, CancellationToken ct) =>
        ActAsProviderAsync(id, (r, me) => r.Approve(me, Now), ct);

    public Task<RequestDto> RejectAsync(int id, string? note, CancellationToken ct) =>
        ActAsProviderAsync(id, (r, me) => r.Reject(me, note, Now), ct);

    public Task<RequestDto> MarkHandedOverAsync(int id, CancellationToken ct) =>
        ActAsProviderAsync(id, (r, me) => r.MarkHandedOver(me, Now), ct);

    // ---------- Requester or provider ----------

    /// <summary>The requester can cancel before handover; the provider can cancel an approved request (with a reason).</summary>
    public Task<RequestDto> CancelAsync(int id, string? note, CancellationToken ct) =>
        ActAsync(id, (r, me) =>
        {
            if (r.RequesterId == me) r.CancelByRequester(me, note, Now);
            else if (r.Resource.OwnerId == me) r.CancelByProvider(me, note, Now);
            else throw new ForbiddenException();
        }, ct);

    // ---------- Requester actions ----------

    public Task<RequestDto> ConfirmReceivedAsync(int id, CancellationToken ct) =>
        ActAsRequesterAsync(id, (r, me) => r.ConfirmReceived(me, Now), ct);

    public Task<RequestDto> ReportNotReceivedAsync(int id, string? note, CancellationToken ct) =>
        ActAsRequesterAsync(id, (r, me) => r.ReportNotReceived(me, note, Now), ct);

    // ---------- Admin actions ----------

    public Task<RequestDto> AdminCancelAsync(int id, string? note, CancellationToken ct) =>
        ActAsync(id, (r, me) => { EnsureAdmin(); r.CancelByAdmin(me, note, Now); }, ct);

    public Task<RequestDto> AdminResolveAsync(int id, bool itemWasReceived, string? note, CancellationToken ct) =>
        ActAsync(id, (r, me) => { EnsureAdmin(); r.Resolve(me, itemWasReceived, note, Now); }, ct);

    // ---------- helpers ----------

    // Action<ResourceRequest, string> is the C# type for "a function that takes a request and a
    // user id and returns nothing". These two helpers wrap the given action with a "who may do this"
    // check (403 if it is the wrong person) and then pass it on to ActAsync.
    private Task<RequestDto> ActAsProviderAsync(int id, Action<ResourceRequest, string> action, CancellationToken ct) =>
        ActAsync(id, (r, me) =>
        {
            if (r.Resource.OwnerId != me) throw new ForbiddenException("Only the giver can do this.");
            action(r, me);
        }, ct);

    private Task<RequestDto> ActAsRequesterAsync(int id, Action<ResourceRequest, string> action, CancellationToken ct) =>
        ActAsync(id, (r, me) =>
        {
            if (r.RequesterId != me) throw new ForbiddenException("Only the person who asked can do this.");
            action(r, me);
        }, ct);

    /// <summary>
    /// Shared steps for every button on a request (approve, reject, cancel, ...):
    /// 1. load the request, 2. check the user may see it, 3. run the given action
    /// (a small function passed in by the caller), 4. save, 5. return the updated request.
    /// This avoids repeating the same load/save code eight times.
    /// </summary>
    private async Task<RequestDto> ActAsync(int id, Action<ResourceRequest, string> action, CancellationToken ct)
    {
        var me = await currentUser.GetAsync(ct);
        // Load the request with its listing (for quantity) and history (to append the change).
        var request = await db.Requests.Include(r => r.Resource).Include(r => r.History)
                          .FirstOrDefaultAsync(r => r.Id == id, ct)
                      ?? throw new NotFoundException("This request could not be found.");
        EnsureCanView(request, me.Id);
        action(request, me.Id);
        // One SaveChanges = one database transaction: the request, the listing's quantity and the
        // new history row are saved together or not at all.
        // If two people change the same listing's quantity at once, SQL Server's rowversion check
        // makes one of them fail with a clear "please try again" message (see ApiExceptionHandler).
        // Limitation: the Requests table has no rowversion. Two actions on the same request that do
        // not touch the quantity (for example "given" and "cancel" pressed at the same moment) are
        // both saved, and the last one wins. See "Concurrency" in docs/architecture.md.
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    /// <summary>
    /// Only the requester, the giver and admins may see a request. Everyone else gets 404
    /// "not found" rather than 403 "forbidden" on purpose: a 403 would confirm that request
    /// number 7 exists, so someone could learn about other members' requests by trying numbers.
    /// (Inside a request we do use 403, e.g. the requester pressing "approve": they may see it,
    /// just not do that.)
    /// </summary>
    private void EnsureCanView(ResourceRequest r, string viewerId)
    {
        if (r.RequesterId != viewerId && r.Resource.OwnerId != viewerId && !currentUser.IsAdmin)
            throw new NotFoundException("This request could not be found.");
    }

    private void EnsureAdmin()
    {
        if (!currentUser.IsAdmin) throw new ForbiddenException();
    }

    private IQueryable<ResourceRequest> WithDetails() =>
        db.Requests
            .Include(r => r.Resource).ThenInclude(x => x.Owner).ThenInclude(o => o.District)
            .Include(r => r.Resource).ThenInclude(x => x.Category)
            .Include(r => r.Resource).ThenInclude(x => x.District)
            .Include(r => r.Requester).ThenInclude(u => u.District);

    private async Task<PagedResult<RequestDto>> ListAsync(IQueryable<ResourceRequest> query, RequestListFilter filter,
        int page, int pageSize, string viewerId, CancellationToken ct)
    {
        // "Open" = still in progress, "Closed" = finished one way or another
        if (filter == RequestListFilter.Open)
            query = query.Where(r => OpenStatuses.Contains(r.Status));
        else if (filter == RequestListFilter.Closed)
            query = query.Where(r => !OpenStatuses.Contains(r.Status));

        // Most recently changed first. AsSplitQuery loads the related tables in separate,
        // simpler SQL queries instead of one very wide JOIN.
        var result = await query
            .OrderByDescending(r => r.UpdatedAt).ThenByDescending(r => r.Id)
            .AsSplitQuery()
            .ToPagedAsync(page, pageSize, ct);

        var items = result.Items.Select(r => ToDto(r, viewerId, includeHistory: false)).ToList();
        return new PagedResult<RequestDto>(items, result.Page, result.PageSize, result.TotalCount);
    }

    /// <summary>Builds the response for one request and applies the contact privacy rules.</summary>
    private RequestDto ToDto(ResourceRequest r, string viewerId, bool includeHistory)
    {
        var owner = r.Resource.Owner;

        // Work out how the viewer is connected to this request
        var role = ViewerRole.Admin;
        if (r.RequesterId == viewerId) role = ViewerRole.Requester;
        else if (owner.Id == viewerId) role = ViewerRole.Provider;

        // Giver: phone is always shown here (logged-in members already see it on the listing).
        // Full address only if the giver is an organisation or chose to share it.
        string? giverAddress = null;
        if (owner.IsAddressPublic || role == ViewerRole.Provider)
            giverAddress = r.Resource.AddressLine ?? owner.AddressLine;
        var provider = ToPerson(owner, r.Resource.District.Name, r.Resource.Area, owner.PhoneNumber, giverAddress);

        // Requester: the giver only sees their phone after approving (and not after cancel/reject/expiry)
        string? requesterPhone = r.Requester.PhoneNumber;
        if (role == ViewerRole.Provider && !r.Status.SharesRequesterContact())
            requesterPhone = null;
        var requester = ToPerson(r.Requester, r.Requester.District.Name, r.Requester.Area, requesterPhone, address: null);

        // The full history is only needed on the details page
        List<HistoryEntryDto>? history = null;
        if (includeHistory)
        {
            history = r.History
                .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
                .Select(h => new HistoryEntryDto(h.FromStatus, h.ToStatus, DescribeActor(h, r, viewerId), h.Note, h.ChangedAt))
                .ToList();
        }

        var resource = new RequestResourceDto(
            r.Resource.Id, r.Resource.Title, r.Resource.Unit,
            r.Resource.Category.Name, r.Resource.Category.Icon, r.Resource.IsActive);

        return new RequestDto(
            r.Id, r.Status, r.Quantity, r.Message, r.CreatedAt, r.UpdatedAt, r.HandedOverAt,
            resource, provider, requester, role,
            AllowedActions(r.Status, role, currentUser.IsAdmin),
            history);
    }

    private static PersonDto ToPerson(AppUser user, string districtName, string area, string? phone, string? address)
    {
        var isOrganisation = user.AccountType == AccountType.Organisation;
        var isVerified = isOrganisation && user.OrganisationStatus == OrganisationStatus.Verified;
        return new PersonDto(user.DisplayName, isOrganisation, isVerified, districtName, area, phone, address);
    }

    private static string DescribeActor(RequestStatusChange h, ResourceRequest r, string viewerId)
    {
        if (h.ChangedById is null) return "Sahyog (automatic)";
        if (h.ChangedById == viewerId) return "You";
        if (h.ChangedById == r.RequesterId) return r.Requester.DisplayName;
        if (h.ChangedById == r.Resource.OwnerId) return r.Resource.Owner.DisplayName;
        return "Sahyog team";
    }

    /// <summary>The buttons the viewer should see. Must match the rules in ResourceRequest.</summary>
    public static IReadOnlyList<string> AllowedActions(RequestStatus status, ViewerRole role, bool isAdmin)
    {
        var actions = new List<string>();
        switch (role)
        {
            case ViewerRole.Provider:
                if (status == RequestStatus.Pending) actions.AddRange([RequestActions.Approve, RequestActions.Reject]);
                if (status == RequestStatus.Approved) actions.AddRange([RequestActions.MarkHandedOver, RequestActions.Cancel]);
                break;
            case ViewerRole.Requester:
                if (status is RequestStatus.Pending or RequestStatus.Approved) actions.Add(RequestActions.Cancel);
                if (status is RequestStatus.HandedOver or RequestStatus.Unconfirmed)
                    actions.AddRange([RequestActions.ConfirmReceived, RequestActions.ReportNotReceived]);
                break;
        }
        if (isAdmin)
        {
            if (status is RequestStatus.Pending or RequestStatus.Approved) actions.Add(RequestActions.AdminCancel);
            if (status.NeedsAdminReview()) actions.Add(RequestActions.AdminResolve);
        }
        return actions;
    }
}
