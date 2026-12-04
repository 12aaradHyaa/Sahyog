using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sahyog.Api.Common;

namespace Sahyog.Api.Features.Resources;

/// <summary>
/// Listings. Browsing is public, but phone numbers and addresses are only included
/// for logged-in members (decided on the server, see ResourceService).
/// </summary>
[ApiController]
[Route("api/resources")]
public class ResourcesController(ResourceService resources) : ControllerBase
{
    /// <summary>Find Help: search and filter active listings.</summary>
    [HttpGet]
    [AllowAnonymous]
    public Task<PagedResult<ResourceDto>> Search([FromQuery] ResourceSearchQuery query, CancellationToken ct) =>
        resources.SearchAsync(query, ct);

    [HttpGet("{id:int}")]
    [AllowAnonymous]
    public Task<ResourceDto> Get(int id, CancellationToken ct) => resources.GetAsync(id, ct);

    /// <summary>Give Help: my own listings.</summary>
    [HttpGet("mine")]
    [Authorize]
    public Task<IReadOnlyList<ResourceDto>> Mine(CancellationToken ct) => resources.GetMineAsync(ct);

    [HttpPost]
    [Authorize]
    public async Task<ActionResult<ResourceDto>> Create(SaveResourceRequest req, CancellationToken ct)
    {
        var created = await resources.CreateAsync(req, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize]
    public Task<ResourceDto> Update(int id, SaveResourceRequest req, CancellationToken ct) =>
        resources.UpdateAsync(id, req, ct);

    /// <summary>Stop showing the listing. Pending requests are automatically rejected.</summary>
    [HttpPost("{id:int}/deactivate")]
    [Authorize]
    public Task<ResourceDto> Deactivate(int id, CancellationToken ct) => resources.DeactivateAsync(id, ct);

    [HttpPost("{id:int}/activate")]
    [Authorize]
    public Task<ResourceDto> Activate(int id, CancellationToken ct) => resources.ActivateAsync(id, ct);
}
