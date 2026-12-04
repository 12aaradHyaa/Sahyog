using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Sahyog.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class AuthController(AuthService auth) : ControllerBase
{
    /// <summary>Create a new account. Organisations start as "Pending" until an admin verifies them.</summary>
    [HttpPost("register")]
    public Task<AuthResponse> Register(RegisterRequest req, CancellationToken ct) => auth.RegisterAsync(req, ct);

    /// <summary>Log in with mobile number and password.</summary>
    [HttpPost("login")]
    public Task<AuthResponse> Login(LoginRequest req, CancellationToken ct) => auth.LoginAsync(req, ct);
}

/// <summary>The logged-in user's own account.</summary>
[ApiController]
[Route("api/me")]
[Authorize]
public class MeController(AuthService auth) : ControllerBase
{
    [HttpGet]
    public Task<ProfileDto> Get(CancellationToken ct) => auth.GetProfileAsync(ct);

    [HttpPut]
    public Task<ProfileDto> Update(UpdateProfileRequest req, CancellationToken ct) => auth.UpdateProfileAsync(req, ct);

    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req, CancellationToken ct)
    {
        await auth.ChangePasswordAsync(req, ct);
        return NoContent();
    }
}

public static class RateLimitPolicies
{
    /// <summary>Limits login/register attempts per IP address to slow down password guessing.</summary>
    public const string Auth = "auth";
}
