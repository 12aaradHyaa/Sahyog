using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.ReferenceData;
using Sahyog.Api.Infrastructure.Auth;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Auth;

/// <summary>Registration, login and the user's own profile.</summary>
public class AuthService(
    AppDbContext db,
    UserManager<AppUser> userManager,
    SignInManager<AppUser> signInManager,
    JwtTokenService tokens,
    LocationValidator locations,
    CurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<AuthResponse> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        // The phone number (normalised, e.g. "+919876543210") is the login name, so "98765 43210"
        // and "+91-9876543210" are the same account.
        PhoneNumber.TryNormalize(req.Phone, out var phone); // already validated by the model
        if (await userManager.FindByNameAsync(phone!) is not null)
            throw new BusinessRuleException("An account with this mobile number already exists. Please log in.", isConflict: true);

        await locations.EnsureValidAsync(req.StateId, req.DistrictId, ct);
        var email = NormalizeEmail(req.Email);
        await EnsureEmailFreeAsync(email, null, ct);

        // Organisations start as Pending: they can log in, but cannot give or ask for items
        // until an admin verifies them (AppUser.CanParticipate).
        var isOrg = req.AccountType == AccountType.Organisation;
        var user = new AppUser
        {
            UserName = phone,
            PhoneNumber = phone,
            Email = email,
            FullName = req.FullName.Trim(),
            AccountType = req.AccountType,
            OrganisationName = isOrg ? req.OrganisationName?.Trim() : null,
            OrganisationStatus = isOrg ? OrganisationStatus.Pending : OrganisationStatus.NotApplicable,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        ApplyLocation(user, req);

        // Identity stores only a salted hash of the password, never the password itself,
        // and checks the password rules set in Program.cs (at least 8 characters).
        var result = await userManager.CreateAsync(user, req.Password);
        if (!result.Succeeded) throw new BusinessRuleException(DescribeIdentityErrors(result));
        // Everyone who registers is a Member; the Admin role is only given by the seeder.
        await userManager.AddToRoleAsync(user, Roles.Member);

        // Registering also logs the person in: the answer contains a token, like a login.
        return await CreateAuthResponseAsync(user, ct);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest req, CancellationToken ct)
    {
        // The same message for "no such number" and "wrong password", so nobody can use the login
        // form to find out which phone numbers have an account.
        const string wrong = "The mobile number or password is wrong. Please try again.";
        if (!PhoneNumber.TryNormalize(req.Phone, out var phone)) throw new BusinessRuleException(wrong);

        var user = await userManager.FindByNameAsync(phone);
        if (user is null) throw new BusinessRuleException(wrong);

        // Checks the password and counts wrong tries (locks the account for 5 minutes after 5 wrong tries).
        var result = await signInManager.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            throw new BusinessRuleException("Too many wrong tries. Please wait 5 minutes and try again.");
        if (!result.Succeeded) throw new BusinessRuleException(wrong);
        // Checked only after the correct password, so a stranger cannot learn that an account is blocked.
        // Blocking also stops tokens issued earlier: CurrentUser.GetAsync checks IsBlocked on every call.
        if (user.IsBlocked)
            throw new ForbiddenException("Your account has been blocked. Please contact Sahyog support.");

        return await CreateAuthResponseAsync(user, ct);
    }

    public async Task<ProfileDto> GetProfileAsync(CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        return await ToProfileAsync(user, ct);
    }

    public async Task<ProfileDto> UpdateProfileAsync(UpdateProfileRequest req, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        if (user.AccountType == AccountType.Organisation)
        {
            if (string.IsNullOrWhiteSpace(req.OrganisationName))
                throw new BusinessRuleException("Please enter your organisation's name.");
            if (string.IsNullOrWhiteSpace(req.AddressLine))
                throw new BusinessRuleException("Organisations must enter their full address.");
            user.OrganisationName = req.OrganisationName.Trim();
        }

        await locations.EnsureValidAsync(req.StateId, req.DistrictId, ct);
        var email = NormalizeEmail(req.Email);
        await EnsureEmailFreeAsync(email, user.Id, ct);

        user.FullName = req.FullName.Trim();
        if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
        {
            user.Email = email;
            user.NormalizedEmail = email?.ToUpperInvariant();
            user.EmailConfirmed = false;
        }
        ApplyLocation(user, req);

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded) throw new BusinessRuleException(DescribeIdentityErrors(result));
        return await ToProfileAsync(user, ct);
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest req, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        var result = await userManager.ChangePasswordAsync(user, req.CurrentPassword, req.NewPassword);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
                throw new BusinessRuleException("Your current password is wrong.");
            throw new BusinessRuleException(DescribeIdentityErrors(result));
        }
    }

    // ---- helpers ----

    private async Task<AuthResponse> CreateAuthResponseAsync(AppUser user, CancellationToken ct)
    {
        var roles = await userManager.GetRolesAsync(user);
        var (token, expires) = tokens.CreateToken(user, roles);
        return new AuthResponse(token, expires, await ToProfileAsync(user, ct, roles));
    }

    public async Task<ProfileDto> ToProfileAsync(AppUser user, CancellationToken ct, IList<string>? roles = null)
    {
        roles ??= await userManager.GetRolesAsync(user);
        var names = await db.Districts.Where(d => d.Id == user.DistrictId)
            .Select(d => new { District = d.Name, State = d.State.Name }).FirstAsync(ct);
        return new ProfileDto(
            user.Id, user.FullName, user.DisplayName, user.PhoneNumber ?? user.UserName!, user.Email,
            user.AccountType, user.OrganisationName, user.OrganisationStatus, user.OrganisationReviewNote,
            user.StateId, names.State, user.DistrictId, names.District, user.Area, user.PinCode,
            user.AddressLine, user.ShowFullAddress, roles.Contains(Roles.Admin), user.CanParticipate, user.CreatedAt);
    }

    private static void ApplyLocation(AppUser user, ProfileFieldsBase req)
    {
        user.StateId = req.StateId;
        user.DistrictId = req.DistrictId;
        user.Area = req.Area.Trim();
        user.PinCode = req.PinCode.Trim();
        user.AddressLine = string.IsNullOrWhiteSpace(req.AddressLine) ? null : req.AddressLine.Trim();
        // Organisations always show their address; individuals choose.
        user.ShowFullAddress = user.AccountType == AccountType.Organisation || req.ShowFullAddress;
    }

    private static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    // Email is optional, but two accounts may not share one. Identity's email index is not unique,
    // so this check is done here (two sign-ups at the very same moment could still slip through).
    private async Task EnsureEmailFreeAsync(string? email, string? exceptUserId, CancellationToken ct)
    {
        if (email is null) return;
        var upper = email.ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == upper && u.Id != exceptUserId, ct))
            throw new BusinessRuleException("This email address is already used by another account.", isConflict: true);
    }

    private static string DescribeIdentityErrors(IdentityResult result) =>
        string.Join(" ", result.Errors.Select(e => e.Description));
}
