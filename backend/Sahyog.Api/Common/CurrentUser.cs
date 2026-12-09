using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;
using Sahyog.Api.Infrastructure.Auth;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Common;

/// <summary>
/// Who is calling the API. Loads the user from the database (once per request) so that
/// "blocked" and "organisation verified" are always up to date, even with an older login token.
/// </summary>
public class CurrentUser(IHttpContextAccessor http, AppDbContext db)
{
    private AppUser? _user;
    private bool _loaded;

    public ClaimsPrincipal? Principal => http.HttpContext?.User;

    public string? Id => Principal?.FindFirstValue(TokenClaims.UserId);

    public bool IsAuthenticated => Id is not null;

    // Read from the role claim inside the token, not from the database (unlike "blocked").
    // NEEDS REVIEW: if an admin's role is ever removed, their existing token still says "Admin"
    // until it expires (up to 7 days). Today no screen or endpoint removes roles, so this cannot
    // happen yet. See "Known security points" in docs/architecture.md for possible fixes.
    public bool IsAdmin => Principal?.IsInRole(Roles.Admin) == true;

    /// <summary>The logged-in user, or null if not logged in (or the account no longer exists).</summary>
    public async Task<AppUser?> FindAsync(CancellationToken ct = default)
    {
        if (_loaded) return _user;
        _loaded = true;
        if (Id is null) return null;
        _user = await db.Users.FirstOrDefaultAsync(u => u.Id == Id, ct);
        return _user;
    }

    /// <summary>The logged-in user; throws 403 if missing or blocked.</summary>
    public async Task<AppUser> GetAsync(CancellationToken ct = default)
    {
        var user = await FindAsync(ct) ?? throw new ForbiddenException("Please log in again.");
        if (user.IsBlocked) throw new ForbiddenException("Your account has been blocked. Please contact Sahyog support.");
        return user;
    }

    /// <summary>
    /// The logged-in user, who must be allowed to give and ask for help
    /// (not blocked; organisations must be verified).
    /// </summary>
    public async Task<AppUser> GetParticipantAsync(CancellationToken ct = default)
    {
        var user = await GetAsync(ct);
        if (!user.CanParticipate)
            throw new ForbiddenException(user.OrganisationStatus == OrganisationStatus.Rejected
                ? "Your organisation was not approved. Please check your profile for details."
                : "Your organisation is being checked by our team. You can give and ask for help once it is approved.");
        return user;
    }

    /// <summary>Can this caller see phone numbers and addresses of givers? (logged in, active participant or admin)</summary>
    public async Task<bool> CanSeeContactDetailsAsync(CancellationToken ct = default)
    {
        var user = await FindAsync(ct);
        return user is not null && !user.IsBlocked && (user.CanParticipate || IsAdmin);
    }
}
