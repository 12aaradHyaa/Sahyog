using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sahyog.Api.Common;

namespace Sahyog.Api.Features.Requests;

[ApiController]
[Route("api/requests")]
[Authorize]
public class RequestsController(RequestService requests) : ControllerBase
{
    /// <summary>Ask for an item.</summary>
    [HttpPost]
    public async Task<ActionResult<RequestDto>> Create(CreateRequestRequest req, CancellationToken ct)
    {
        var created = await requests.CreateAsync(req, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    /// <summary>My Requests: things I asked for.</summary>
    [HttpGet("mine")]
    public Task<PagedResult<RequestDto>> Mine([FromQuery] RequestListFilter filter = RequestListFilter.Open,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        requests.ListMineAsync(filter, page, pageSize, ct);

    /// <summary>Requests from other people for my listings.</summary>
    [HttpGet("incoming")]
    public Task<PagedResult<RequestDto>> Incoming([FromQuery] RequestListFilter filter = RequestListFilter.Open,
        [FromQuery] int? resourceId = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        requests.ListIncomingAsync(filter, resourceId, page, pageSize, ct);

    /// <summary>One request with its full history.</summary>
    [HttpGet("{id:int}")]
    public Task<RequestDto> Get(int id, CancellationToken ct) => requests.GetAsync(id, ct);

    [HttpPost("{id:int}/approve")]
    public Task<RequestDto> Approve(int id, CancellationToken ct) => requests.ApproveAsync(id, ct);

    [HttpPost("{id:int}/reject")]
    public Task<RequestDto> Reject(int id, RequestNote body, CancellationToken ct) => requests.RejectAsync(id, body.Note, ct);

    /// <summary>Giver: "I have given it".</summary>
    [HttpPost("{id:int}/handed-over")]
    public Task<RequestDto> HandedOver(int id, CancellationToken ct) => requests.MarkHandedOverAsync(id, ct);

    [HttpPost("{id:int}/cancel")]
    public Task<RequestDto> Cancel(int id, RequestNote body, CancellationToken ct) => requests.CancelAsync(id, body.Note, ct);

    /// <summary>Receiver: "I have received it".</summary>
    [HttpPost("{id:int}/received")]
    public Task<RequestDto> Received(int id, CancellationToken ct) => requests.ConfirmReceivedAsync(id, ct);

    /// <summary>Receiver: "I did not receive it" (flags the request for an admin).</summary>
    [HttpPost("{id:int}/not-received")]
    public Task<RequestDto> NotReceived(int id, RequestNote body, CancellationToken ct) =>
        requests.ReportNotReceivedAsync(id, body.Note, ct);
}
