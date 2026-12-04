using System.ComponentModel.DataAnnotations;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Features.Requests;

public class CreateRequestRequest
{
    [Range(1, int.MaxValue)]
    public int ResourceId { get; set; }

    [Range(1, ResourceRequest.MaxQuantity, ErrorMessage = "Please ask for at least 1.")]
    public int Quantity { get; set; } = 1;

    [StringLength(500, ErrorMessage = "Message is too long (500 letters at most).")]
    public string? Message { get; set; }
}

/// <summary>An optional (or, for some actions, required) note explaining an action.</summary>
public class RequestNote
{
    [StringLength(500, ErrorMessage = "Note is too long (500 letters at most).")]
    public string? Note { get; set; }
}

/// <summary>Which list to show on My Requests.</summary>
public enum RequestListFilter
{
    /// <summary>Still in progress (default).</summary>
    Open,
    /// <summary>Finished: completed, rejected, cancelled, expired, closed.</summary>
    Closed,
    All,
}

/// <summary>
/// Actions the viewer can take right now. The frontend shows exactly these buttons,
/// so users never see a button that would fail.
/// </summary>
public static class RequestActions
{
    public const string Approve = "approve";
    public const string Reject = "reject";
    public const string MarkHandedOver = "handed-over";
    public const string Cancel = "cancel";
    public const string ConfirmReceived = "received";
    public const string ReportNotReceived = "not-received";
    public const string AdminCancel = "admin-cancel";
    public const string AdminResolve = "admin-resolve";
}

public enum ViewerRole
{
    Requester,
    Provider,
    Admin,
}

public record PersonDto(
    string DisplayName,
    bool IsOrganisation,
    bool IsVerified,
    string DistrictName,
    string Area,
    /// <summary>Null when the privacy rules do not allow sharing it.</summary>
    string? Phone,
    string? AddressLine);

public record RequestResourceDto(int Id, string Title, string Unit, string CategoryName, string CategoryIcon, bool IsActive);

public record HistoryEntryDto(RequestStatus? FromStatus, RequestStatus ToStatus, string ChangedBy, string? Note, DateTime ChangedAt);

public record RequestDto(
    int Id,
    RequestStatus Status,
    int Quantity,
    string? Message,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    DateTime? HandedOverAt,
    RequestResourceDto Resource,
    PersonDto Provider,
    PersonDto Requester,
    ViewerRole ViewerRole,
    IReadOnlyList<string> AllowedActions,
    /// <summary>Only filled in on the details endpoint.</summary>
    IReadOnlyList<HistoryEntryDto>? History);
