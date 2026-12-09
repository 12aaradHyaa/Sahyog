namespace Sahyog.Api.Domain;

/// <summary>Whether an account belongs to a person or to an organisation (NGO, hospital, ...).</summary>
public enum AccountType
{
    Individual,
    Organisation,
}

/// <summary>Admin verification state of an organisation account. Individuals are always NotApplicable.</summary>
public enum OrganisationStatus
{
    NotApplicable,
    Pending,
    Verified,
    Rejected,
}

/// <summary>
/// Life cycle of a request. See docs/requirements.md for the diagram.
/// Pending -> Approved -> HandedOver -> Completed, with Rejected / Cancelled / Expired /
/// Disputed / Unconfirmed / ClosedNotReceived as the other outcomes.
/// </summary>
public enum RequestStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled,
    Expired,
    HandedOver,
    Completed,
    Disputed,
    Unconfirmed,
    ClosedNotReceived,
}

public static class RequestStatusExtensions
{
    /// <summary>
    /// "Open" requests still involve the resource: a member may have only one open request per listing.
    /// Keep in sync with the filtered unique index in AppDbContext.
    ///
    /// This is the one written definition of the rule, but database queries cannot call it:
    /// EF Core can only turn simple comparisons into SQL, not our own C# methods. So the queries in
    /// RequestService.CreateAsync, ResourceService.GetAsync and AdminService.GetSummaryAsync write
    /// the same three statuses out by hand. Change all of them together.
    ///
    /// Not the same as the "In progress" tab of My Requests (RequestService.OpenStatuses), which
    /// also includes Disputed and Unconfirmed because the member is still waiting for an outcome.
    /// </summary>
    public static bool IsOpen(this RequestStatus status) =>
        status is RequestStatus.Pending or RequestStatus.Approved or RequestStatus.HandedOver;

    /// <summary>Statuses in which the requester's phone number is shared with the provider.</summary>
    public static bool SharesRequesterContact(this RequestStatus status) =>
        status is RequestStatus.Approved or RequestStatus.HandedOver or RequestStatus.Completed
            or RequestStatus.Disputed or RequestStatus.Unconfirmed or RequestStatus.ClosedNotReceived;

    /// <summary>Statuses an admin needs to look at.</summary>
    public static bool NeedsAdminReview(this RequestStatus status) =>
        status is RequestStatus.Disputed or RequestStatus.Unconfirmed;
}
