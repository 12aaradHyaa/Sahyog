namespace Sahyog.Api.Domain;

/// <summary>
/// A member asking for some quantity of a <see cref="Resource"/>.
///
/// All status changes go through the methods below so that every rule lives in one place
/// and every change is written to <see cref="History"/> (the transparency record).
/// The methods check *whether the change is allowed in the current status*; checking
/// *who* is making the change (requester / provider / admin) is done by RequestService.
/// </summary>
public class ResourceRequest
{
    public static readonly TimeSpan PendingExpiry = TimeSpan.FromDays(14);
    public static readonly TimeSpan ConfirmationWindow = TimeSpan.FromDays(7);
    public const int MaxQuantity = 10_000;

    public int Id { get; set; }

    public int ResourceId { get; set; }
    public Resource Resource { get; set; } = null!;

    public string RequesterId { get; set; } = "";
    public AppUser Requester { get; set; } = null!;

    public int Quantity { get; set; }

    /// <summary>Optional note from the requester, e.g. why they need it.</summary>
    public string? Message { get; set; }

    public RequestStatus Status { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? HandedOverAt { get; set; }

    public List<RequestStatusChange> History { get; set; } = [];

    /// <summary>
    /// Creates a new Pending request after checking the listing-level rules.
    /// No quantity is taken yet: many people may ask, and only the giver's approval reserves items.
    /// </summary>
    public static ResourceRequest Create(Resource resource, string requesterId, int quantity, string? message, DateTime now)
    {
        if (!resource.IsActive)
            throw new BusinessRuleException("This item is no longer available.");
        if (resource.OwnerId == requesterId)
            throw new BusinessRuleException("You cannot ask for your own item.");
        if (quantity < 1)
            throw new BusinessRuleException("Please ask for at least 1.");
        if (resource.QuantityAvailable == 0)
            throw new BusinessRuleException("Sorry, this item has all been given away.");
        if (quantity > resource.QuantityAvailable)
            throw new BusinessRuleException(
                $"Only {resource.QuantityAvailable} {resource.Unit} available. Please ask for {resource.QuantityAvailable} or less.");

        var request = new ResourceRequest
        {
            Resource = resource,
            ResourceId = resource.Id,
            RequesterId = requesterId,
            Quantity = quantity,
            Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim(),
            Status = RequestStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now,
        };
        request.History.Add(new RequestStatusChange
        {
            FromStatus = null,
            ToStatus = RequestStatus.Pending,
            ChangedById = requesterId,
            Note = request.Message,
            ChangedAt = now,
        });
        return request;
    }

    // ---- Provider actions ----

    /// <summary>Giver says yes: the quantity is reserved now, so it disappears from Find Help.</summary>
    public void Approve(string providerId, DateTime now)
    {
        EnsureStatus("approve", RequestStatus.Pending);
        Resource.Reserve(Quantity);
        ChangeStatus(RequestStatus.Approved, providerId, null, now);
    }

    /// <summary>
    /// Giver says no. The reason is optional (unlike cancelling an approved request): nothing was
    /// promised yet, and no quantity was reserved, so there is nothing to undo.
    /// </summary>
    public void Reject(string providerId, string? reason, DateTime now)
    {
        EnsureStatus("reject", RequestStatus.Pending);
        ChangeStatus(RequestStatus.Rejected, providerId, reason, now);
    }

    /// <summary>
    /// "I have given it". The items now count as given (quantity is never returned after this),
    /// and the receiver has 7 days to confirm (see TryMarkUnconfirmed).
    /// </summary>
    public void MarkHandedOver(string providerId, DateTime now)
    {
        EnsureStatus("mark as given", RequestStatus.Approved);
        HandedOverAt = now;
        ChangeStatus(RequestStatus.HandedOver, providerId, null, now);
    }

    /// <summary>Provider cancels after approving (e.g. item damaged). A reason is required.</summary>
    public void CancelByProvider(string providerId, string? reason, DateTime now)
    {
        RequireNote(reason, "Please tell the requester why you are cancelling.");
        EnsureStatus("cancel", RequestStatus.Approved);
        Resource.Release(Quantity);
        ChangeStatus(RequestStatus.Cancelled, providerId, reason, now);
    }

    // ---- Requester actions ----

    /// <summary>Requester changes their mind. Reserved items go back to the listing only if it was approved.</summary>
    public void CancelByRequester(string requesterId, string? reason, DateTime now)
    {
        EnsureStatus("cancel", RequestStatus.Pending, RequestStatus.Approved);
        if (Status == RequestStatus.Approved) Resource.Release(Quantity);
        ChangeStatus(RequestStatus.Cancelled, requesterId, reason, now);
    }

    /// <summary>"I have received it". Also allowed after the request became Unconfirmed.</summary>
    public void ConfirmReceived(string requesterId, DateTime now)
    {
        EnsureStatus("confirm", RequestStatus.HandedOver, RequestStatus.Unconfirmed);
        ChangeStatus(RequestStatus.Completed, requesterId, null, now);
    }

    /// <summary>"I did not receive it" -> flagged for an admin.</summary>
    public void ReportNotReceived(string requesterId, string? note, DateTime now)
    {
        EnsureStatus("report", RequestStatus.HandedOver, RequestStatus.Unconfirmed);
        ChangeStatus(RequestStatus.Disputed, requesterId, note, now);
    }

    // ---- Admin actions ----

    /// <summary>
    /// Admin decides a Disputed or Unconfirmed request. Either way the quantity stays given:
    /// the giver already handed it over, so it cannot be offered to someone else.
    /// </summary>
    public void Resolve(string adminId, bool itemWasReceived, string? note, DateTime now)
    {
        RequireNote(note, "Please write a short reason for this decision.");
        EnsureStatus("close", RequestStatus.Disputed, RequestStatus.Unconfirmed);
        ChangeStatus(itemWasReceived ? RequestStatus.Completed : RequestStatus.ClosedNotReceived, adminId, note, now);
    }

    /// <summary>Admin stops a suspicious request before handover.</summary>
    public void CancelByAdmin(string adminId, string? note, DateTime now)
    {
        RequireNote(note, "Please write a short reason for cancelling.");
        EnsureStatus("cancel", RequestStatus.Pending, RequestStatus.Approved);
        if (Status == RequestStatus.Approved) Resource.Release(Quantity);
        ChangeStatus(RequestStatus.Cancelled, adminId, note, now);
    }

    // ---- Automatic (system) changes: ChangedById is null ----

    /// <summary>Pending requests the provider never answered expire after 14 days.</summary>
    public bool TryExpire(DateTime now)
    {
        if (Status != RequestStatus.Pending || now - CreatedAt < PendingExpiry) return false;
        ChangeStatus(RequestStatus.Expired, null, "No reply from the giver within 14 days.", now);
        return true;
    }

    /// <summary>Handed over but not confirmed within 7 days -> admin review.</summary>
    public bool TryMarkUnconfirmed(DateTime now)
    {
        if (Status != RequestStatus.HandedOver || HandedOverAt is null || now - HandedOverAt.Value < ConfirmationWindow)
            return false;
        ChangeStatus(RequestStatus.Unconfirmed, null, "The receiver did not confirm within 7 days.", now);
        return true;
    }

    /// <summary>The listing was closed, so pending requests on it are rejected.</summary>
    public bool TryRejectBecauseListingClosed(DateTime now)
    {
        if (Status != RequestStatus.Pending) return false;
        ChangeStatus(RequestStatus.Rejected, null, "This item is no longer available.", now);
        return true;
    }

    // ---- helpers ----

    private void EnsureStatus(string action, params RequestStatus[] allowed)
    {
        if (!allowed.Contains(Status))
            throw new BusinessRuleException(
                $"You cannot {action} this request because it is now \"{Status.ToDisplayText()}\".", isConflict: true);
    }

    private static void RequireNote(string? note, string message)
    {
        if (string.IsNullOrWhiteSpace(note)) throw new BusinessRuleException(message);
    }

    private void ChangeStatus(RequestStatus to, string? actorId, string? note, DateTime now)
    {
        History.Add(new RequestStatusChange
        {
            FromStatus = Status,
            ToStatus = to,
            ChangedById = actorId,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            ChangedAt = now,
        });
        Status = to;
        UpdatedAt = now;
    }
}

/// <summary>One row of a request's history: who changed what, when and why.</summary>
public class RequestStatusChange
{
    public int Id { get; set; }
    public int RequestId { get; set; }
    public RequestStatus? FromStatus { get; set; }
    public RequestStatus ToStatus { get; set; }

    /// <summary>Null when Sahyog changed it automatically.</summary>
    public string? ChangedById { get; set; }
    public AppUser? ChangedBy { get; set; }

    public string? Note { get; set; }
    public DateTime ChangedAt { get; set; }
}

public static class RequestStatusText
{
    /// <summary>Everyday wording used in messages. The frontend has its own (translatable) labels.</summary>
    public static string ToDisplayText(this RequestStatus status) => status switch
    {
        RequestStatus.Pending => "Waiting for reply",
        RequestStatus.Approved => "Approved",
        RequestStatus.Rejected => "Not approved",
        RequestStatus.Cancelled => "Cancelled",
        RequestStatus.Expired => "Expired",
        RequestStatus.HandedOver => "Given",
        RequestStatus.Completed => "Completed",
        RequestStatus.Disputed => "Problem reported",
        RequestStatus.Unconfirmed => "Not confirmed",
        RequestStatus.ClosedNotReceived => "Closed - not received",
        _ => status.ToString(),
    };
}
