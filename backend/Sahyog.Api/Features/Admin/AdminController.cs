using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Requests;
using Sahyog.Api.Features.Resources;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Admin;

/// <summary>Admin dashboard API. Only accounts with the Admin role can call these.</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.Admin)]
public class AdminController(AdminService admin, RequestService requests) : ControllerBase
{
    [HttpGet("summary")]
    public Task<AdminSummaryDto> Summary(CancellationToken ct) => admin.GetSummaryAsync(ct);

    // ----- Users and organisations -----

    [HttpGet("users")]
    public Task<PagedResult<AdminUserDto>> Users([FromQuery] string? search, [FromQuery] OrganisationStatus? organisationStatus,
        [FromQuery] bool? blocked, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        admin.ListUsersAsync(search, organisationStatus, blocked, page, pageSize, ct);

    [HttpPost("users/{id}/verify-organisation")]
    public async Task<IActionResult> VerifyOrganisation(string id, CancellationToken ct)
    {
        await admin.VerifyOrganisationAsync(id, ct);
        return NoContent();
    }

    [HttpPost("users/{id}/reject-organisation")]
    public async Task<IActionResult> RejectOrganisation(string id, AdminNote body, CancellationToken ct)
    {
        await admin.RejectOrganisationAsync(id, body.Note, ct);
        return NoContent();
    }

    [HttpPost("users/{id}/block")]
    public async Task<IActionResult> Block(string id, AdminNote body, CancellationToken ct)
    {
        await admin.BlockUserAsync(id, body.Note, ct);
        return NoContent();
    }

    [HttpPost("users/{id}/unblock")]
    public async Task<IActionResult> Unblock(string id, CancellationToken ct)
    {
        await admin.UnblockUserAsync(id, ct);
        return NoContent();
    }

    [HttpPost("users/{id}/reset-password")]
    public async Task<IActionResult> ResetPassword(string id, ResetPasswordRequest body, CancellationToken ct)
    {
        await admin.ResetPasswordAsync(id, body.NewPassword, ct);
        return NoContent();
    }

    // ----- Listings -----

    [HttpPost("resources/{id:int}/hide")]
    public Task<ResourceDto> HideResource(int id, AdminNote body, CancellationToken ct) =>
        admin.HideResourceAsync(id, body.Note, ct);

    // ----- Requests -----

    /// <summary>All requests. needsReview=true shows only Disputed and Unconfirmed ones.</summary>
    [HttpGet("requests")]
    public Task<PagedResult<RequestDto>> Requests([FromQuery] RequestStatus? status, [FromQuery] bool needsReview = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        requests.ListAllAsync(status, needsReview, page, pageSize, ct);

    [HttpPost("requests/{id:int}/cancel")]
    public Task<RequestDto> CancelRequest(int id, AdminNote body, CancellationToken ct) =>
        requests.AdminCancelAsync(id, body.Note, ct);

    [HttpPost("requests/{id:int}/resolve")]
    public Task<RequestDto> ResolveRequest(int id, ResolveRequestBody body, CancellationToken ct) =>
        requests.AdminResolveAsync(id, body.ItemWasReceived, body.Note, ct);
}
