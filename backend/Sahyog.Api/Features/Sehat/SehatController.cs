using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Sehat;

/// <summary>Sahyog Sehat for everyone: the one featured article.</summary>
[ApiController]
[Route("api/sehat")]
[AllowAnonymous]
public class SehatController(SehatService sehat) : ControllerBase
{
    /// <summary>The featured article. 204 No Content when nothing has been published yet.</summary>
    [HttpGet("current")]
    public async Task<ActionResult<SehatArticleDto>> Current(CancellationToken ct)
    {
        var article = await sehat.GetFeaturedAsync(ct);
        if (article is null) return NoContent();
        return article;
    }
}

/// <summary>Sahyog Sehat for admins: write, edit and publish. Members get 403, visitors 401.</summary>
[ApiController]
[Route("api/admin/sehat")]
[Authorize(Roles = Roles.Admin)]
public class SehatAdminController(SehatService sehat) : ControllerBase
{
    /// <summary>The featured article and the unpublished draft (either may be null).</summary>
    [HttpGet]
    public Task<SehatAdminViewDto> Get(CancellationToken ct) => sehat.GetAdminViewAsync(ct);

    /// <summary>Save a new draft (not shown to members until published).</summary>
    [HttpPost]
    public Task<SehatArticleDto> Create(SaveSehatArticleRequest body, CancellationToken ct) => sehat.CreateDraftAsync(body, ct);

    /// <summary>Change the draft, or the featured article (members see the change at once).</summary>
    [HttpPut("{id:int}")]
    public Task<SehatArticleDto> Update(int id, SaveSehatArticleRequest body, CancellationToken ct) => sehat.UpdateAsync(id, body, ct);

    /// <summary>Make the draft the featured article. The previous one stops being shown.</summary>
    [HttpPost("{id:int}/publish")]
    public Task<SehatArticleDto> Publish(int id, CancellationToken ct) => sehat.PublishAsync(id, ct);
}
