using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Resources;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Admin;

/// <summary>
/// Platform management: verify organisations, block users, reset passwords, hide listings.
/// (Request monitoring/resolution is in RequestService.) Every method requires the Admin role,
/// enforced by AdminController's [Authorize(Roles = Admin)].
/// </summary>
public class AdminService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    CurrentUser currentUser,
    ResourceService resources,
    TimeProvider clock,
    ILogger<AdminService> logger)
{
    public async Task<AdminSummaryDto> GetSummaryAsync(CancellationToken ct)
    {
        await currentUser.GetAsync(ct);

        // Simple counts for the admin home screen
        var organisationsWaiting = await db.Users.CountAsync(
            u => u.AccountType == AccountType.Organisation && u.OrganisationStatus == OrganisationStatus.Pending, ct);
        var requestsNeedingReview = await db.Requests.CountAsync(
            r => r.Status == RequestStatus.Disputed || r.Status == RequestStatus.Unconfirmed, ct);
        // "Open" here = RequestStatusExtensions.IsOpen() (written out so EF Core can translate it to SQL)
        var openRequests = await db.Requests.CountAsync(
            r => r.Status == RequestStatus.Pending || r.Status == RequestStatus.Approved || r.Status == RequestStatus.HandedOver, ct);
        var activeListings = await db.Resources.CountAsync(r => r.IsActive, ct);
        var members = await db.Users.CountAsync(ct);
        var completedRequests = await db.Requests.CountAsync(r => r.Status == RequestStatus.Completed, ct);

        return new AdminSummaryDto(organisationsWaiting, requestsNeedingReview, openRequests,
            activeListings, members, completedRequests);
    }

    /// <summary>Users list with optional search (name, organisation, phone) and filters.</summary>
    public async Task<PagedResult<AdminUserDto>> ListUsersAsync(string? search, OrganisationStatus? organisationStatus,
        bool? blocked, int page, int pageSize, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        var query = db.Users.Include(u => u.State).Include(u => u.District).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();

            // If the admin typed a phone number in any format, search for it in our stored "+91..." form
            var phoneText = text;
            if (PhoneNumber.TryNormalize(text, out var normalizedPhone))
                phoneText = normalizedPhone;

            query = query.Where(u =>
                u.FullName.Contains(text) ||
                (u.OrganisationName != null && u.OrganisationName.Contains(text)) ||
                u.UserName!.Contains(phoneText));
        }

        if (organisationStatus is not null)
            query = query.Where(u => u.AccountType == AccountType.Organisation && u.OrganisationStatus == organisationStatus);

        if (blocked is not null)
            query = query.Where(u => u.IsBlocked == blocked);

        // Newest accounts first
        var users = await query.OrderByDescending(u => u.CreatedAt).ToPagedAsync(page, pageSize, ct);

        // Find out which of these users are admins (one small query for the ids)
        var adminIds = (await userManager.GetUsersInRoleAsync(Roles.Admin)).Select(u => u.Id).ToHashSet();

        var items = users.Items.Select(u => ToAdminUserDto(u, adminIds.Contains(u.Id))).ToList();
        return new PagedResult<AdminUserDto>(items, users.Page, users.PageSize, users.TotalCount);
    }

    private static AdminUserDto ToAdminUserDto(AppUser u, bool isAdmin) => new(
        u.Id, u.FullName, u.DisplayName, u.PhoneNumber ?? u.UserName!, u.Email,
        u.AccountType, u.OrganisationName, u.OrganisationStatus, u.OrganisationReviewNote,
        u.State.Name, u.District.Name, u.Area, u.PinCode, u.AddressLine,
        isAdmin, u.IsBlocked, u.BlockedReason, u.CreatedAt);

    public Task VerifyOrganisationAsync(string userId, CancellationToken ct) =>
        UpdateUserAsync(userId, u =>
        {
            EnsureOrganisation(u);
            u.OrganisationStatus = OrganisationStatus.Verified;
            u.OrganisationReviewNote = null;
        }, "verified organisation", ct);

    public Task RejectOrganisationAsync(string userId, string? note, CancellationToken ct) =>
        UpdateUserAsync(userId, u =>
        {
            EnsureOrganisation(u);
            RequireNote(note, "Please write why the organisation was not approved. They will see this.");
            u.OrganisationStatus = OrganisationStatus.Rejected;
            u.OrganisationReviewNote = note!.Trim();
        }, "rejected organisation", ct);

    public Task BlockUserAsync(string userId, string? note, CancellationToken ct) =>
        UpdateUserAsync(userId, u =>
        {
            RequireNote(note, "Please write why this account is being blocked.");
            if (u.Id == currentUser.Id) throw new BusinessRuleException("You cannot block your own account.");
            u.IsBlocked = true;
            u.BlockedReason = note!.Trim();
        }, "blocked user", ct);

    public Task UnblockUserAsync(string userId, CancellationToken ct) =>
        UpdateUserAsync(userId, u =>
        {
            u.IsBlocked = false;
            u.BlockedReason = null;
        }, "unblocked user", ct);

    /// <summary>Version 1 password recovery: an admin sets a new password and tells the user.</summary>
    public async Task ResetPasswordAsync(string userId, string newPassword, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        var user = await userManager.FindByIdAsync(userId) ?? throw new NotFoundException("This account could not be found.");

        var validation = await ValidatePasswordAsync(user, newPassword);
        if (validation is not null) throw new BusinessRuleException(validation);

        var removed = await userManager.RemovePasswordAsync(user);
        var added = removed.Succeeded ? await userManager.AddPasswordAsync(user, newPassword) : removed;
        if (!added.Succeeded) throw new BusinessRuleException(string.Join(" ", added.Errors.Select(e => e.Description)));
        await userManager.SetLockoutEndDateAsync(user, null);
        await userManager.ResetAccessFailedCountAsync(user);
        logger.LogInformation("Admin {AdminId} reset the password of user {UserId}", currentUser.Id, userId);
    }

    /// <summary>Hide a listing (e.g. suspicious). Its pending requests are rejected; the owner cannot show it again.</summary>
    public async Task<ResourceDto> HideResourceAsync(int resourceId, string? note, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        RequireNote(note, "Please write why this item is being hidden. The giver will see this.");
        var resource = await db.Resources.FirstOrDefaultAsync(r => r.Id == resourceId, ct)
                       ?? throw new NotFoundException("This item could not be found.");
        await resources.CloseListingAsync(resource, note!.Trim(), ct);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Admin {AdminId} hid resource {ResourceId}", currentUser.Id, resourceId);
        return await resources.GetAsync(resourceId, ct);
    }

    // ---- helpers ----

    /// <summary>
    /// Shared steps for verify / reject / block / unblock: load the account, apply the change,
    /// save, and write a log line. "change" is a small function (lambda) given by the caller, for
    /// example "u => { u.IsBlocked = true; ... }". If it throws (e.g. a missing reason), nothing is saved.
    /// </summary>
    private async Task UpdateUserAsync(string userId, Action<AppUser> change, string what, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
                   ?? throw new NotFoundException("This account could not be found.");
        change(user);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Admin {AdminId} {What} {UserId} at {Time}", currentUser.Id, what, userId, clock.GetUtcNow());
    }

    private async Task<string?> ValidatePasswordAsync(AppUser user, string password)
    {
        foreach (var validator in userManager.PasswordValidators)
        {
            var result = await validator.ValidateAsync(userManager, user, password);
            if (!result.Succeeded) return string.Join(" ", result.Errors.Select(e => e.Description));
        }
        return null;
    }

    private static void EnsureOrganisation(AppUser u)
    {
        if (u.AccountType != AccountType.Organisation)
            throw new BusinessRuleException("This account is not an organisation.");
    }

    private static void RequireNote(string? note, string message)
    {
        if (string.IsNullOrWhiteSpace(note)) throw new BusinessRuleException(message);
    }
}
