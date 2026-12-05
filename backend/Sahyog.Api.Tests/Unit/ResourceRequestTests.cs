using Sahyog.Api.Domain;
using Sahyog.Api.Features.Requests;

namespace Sahyog.Api.Tests.Unit;

/// <summary>Business rules of the request life cycle and quantity reservation (no database needed).</summary>
public class ResourceRequestTests
{
    private const string Giver = "giver";
    private const string Asker = "asker";
    private const string AdminId = "admin";
    private static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private static Resource Listing(int quantity = 10) => new()
    {
        Id = 1, OwnerId = Giver, Title = "Rice", Unit = "kg", QuantityAvailable = quantity, IsActive = true,
    };

    private static ResourceRequest NewRequest(Resource? r = null, int qty = 3) =>
        ResourceRequest.Create(r ?? Listing(), Asker, qty, "  for my family  ", T0);

    [Fact]
    public void Create_starts_pending_with_history_and_does_not_reserve_quantity()
    {
        var listing = Listing();
        var req = NewRequest(listing);

        Assert.Equal(RequestStatus.Pending, req.Status);
        Assert.Equal("for my family", req.Message);
        Assert.Equal(10, listing.QuantityAvailable);
        var h = Assert.Single(req.History);
        Assert.Null(h.FromStatus);
        Assert.Equal(RequestStatus.Pending, h.ToStatus);
    }

    [Fact]
    public void Cannot_ask_for_own_item() =>
        Assert.Throws<BusinessRuleException>(() => ResourceRequest.Create(Listing(), Giver, 1, null, T0));

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Cannot_ask_for_zero_or_more_than_available(int qty) =>
        Assert.Throws<BusinessRuleException>(() => ResourceRequest.Create(Listing(10), Asker, qty, null, T0));

    [Fact]
    public void Asking_when_nothing_is_left_says_it_has_all_been_given_away()
    {
        var error = Assert.Throws<BusinessRuleException>(() => ResourceRequest.Create(Listing(0), Asker, 1, null, T0));
        Assert.Equal("Sorry, this item has all been given away.", error.Message);
    }

    [Fact]
    public void Cannot_ask_for_inactive_listing()
    {
        var listing = Listing();
        listing.IsActive = false;
        Assert.Throws<BusinessRuleException>(() => ResourceRequest.Create(listing, Asker, 1, null, T0));
    }

    [Fact]
    public void Approve_reserves_quantity()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 3);

        req.Approve(Giver, T0.AddHours(1));

        Assert.Equal(RequestStatus.Approved, req.Status);
        Assert.Equal(7, listing.QuantityAvailable);
    }

    [Fact]
    public void Approve_fails_when_not_enough_left_and_reserves_nothing()
    {
        var listing = Listing(5);
        var first = NewRequest(listing, 4);
        var second = ResourceRequest.Create(listing, "someone-else", 3, null, T0);
        first.Approve(Giver, T0);

        var ex = Assert.Throws<BusinessRuleException>(() => second.Approve(Giver, T0));

        Assert.True(ex.IsConflict);
        Assert.Equal(1, listing.QuantityAvailable);
        Assert.Equal(RequestStatus.Pending, second.Status);
    }

    [Fact]
    public void Full_happy_path_records_every_step()
    {
        var req = NewRequest();
        req.Approve(Giver, T0.AddHours(1));
        req.MarkHandedOver(Giver, T0.AddHours(2));
        req.ConfirmReceived(Asker, T0.AddHours(3));

        Assert.Equal(RequestStatus.Completed, req.Status);
        Assert.Equal(T0.AddHours(2), req.HandedOverAt);
        Assert.Equal(
            [RequestStatus.Pending, RequestStatus.Approved, RequestStatus.HandedOver, RequestStatus.Completed],
            req.History.Select(h => h.ToStatus));
    }

    [Fact]
    public void Requester_cancel_after_approval_restores_quantity()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 4);
        req.Approve(Giver, T0);

        req.CancelByRequester(Asker, null, T0.AddHours(1));

        Assert.Equal(RequestStatus.Cancelled, req.Status);
        Assert.Equal(10, listing.QuantityAvailable);
    }

    [Fact]
    public void Requester_cancel_while_pending_does_not_change_quantity()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 4);
        req.CancelByRequester(Asker, null, T0);
        Assert.Equal(10, listing.QuantityAvailable);
    }

    [Fact]
    public void Provider_cancel_needs_reason_and_restores_quantity()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 4);
        req.Approve(Giver, T0);

        Assert.Throws<BusinessRuleException>(() => req.CancelByProvider(Giver, " ", T0));
        req.CancelByProvider(Giver, "Item got damaged", T0);

        Assert.Equal(RequestStatus.Cancelled, req.Status);
        Assert.Equal(10, listing.QuantityAvailable);
        Assert.Equal("Item got damaged", req.History.Last().Note);
    }

    [Fact]
    public void Cannot_cancel_after_handover_and_quantity_stays_given()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 4);
        req.Approve(Giver, T0);
        req.MarkHandedOver(Giver, T0);

        Assert.Throws<BusinessRuleException>(() => req.CancelByRequester(Asker, null, T0));
        Assert.Equal(6, listing.QuantityAvailable);
    }

    [Fact]
    public void Cannot_skip_steps()
    {
        var req = NewRequest();
        Assert.Throws<BusinessRuleException>(() => req.MarkHandedOver(Giver, T0));
        Assert.Throws<BusinessRuleException>(() => req.ConfirmReceived(Asker, T0));
        req.Reject(Giver, "Sorry", T0);
        Assert.Throws<BusinessRuleException>(() => req.Approve(Giver, T0));
    }

    [Fact]
    public void Not_received_is_disputed_and_admin_resolves_it()
    {
        var req = NewRequest();
        req.Approve(Giver, T0);
        req.MarkHandedOver(Giver, T0);

        req.ReportNotReceived(Asker, "Nobody came", T0);
        Assert.Equal(RequestStatus.Disputed, req.Status);

        Assert.Throws<BusinessRuleException>(() => req.Resolve(AdminId, false, "", T0));
        req.Resolve(AdminId, itemWasReceived: false, "Giver could not show proof", T0);
        Assert.Equal(RequestStatus.ClosedNotReceived, req.Status);
    }

    [Fact]
    public void Handover_not_confirmed_in_7_days_becomes_unconfirmed_not_completed()
    {
        var req = NewRequest();
        req.Approve(Giver, T0);
        req.MarkHandedOver(Giver, T0);

        Assert.False(req.TryMarkUnconfirmed(T0.AddDays(6)));
        Assert.True(req.TryMarkUnconfirmed(T0.AddDays(7)));
        Assert.Equal(RequestStatus.Unconfirmed, req.Status);
        Assert.Null(req.History.Last().ChangedById); // automatic

        // The receiver can still confirm late, and the history records who did it.
        req.ConfirmReceived(Asker, T0.AddDays(8));
        Assert.Equal(RequestStatus.Completed, req.Status);
        var lateConfirmation = req.History.Last();
        Assert.Equal(RequestStatus.Unconfirmed, lateConfirmation.FromStatus);
        Assert.Equal(RequestStatus.Completed, lateConfirmation.ToStatus);
        Assert.Equal(Asker, lateConfirmation.ChangedById);
        Assert.Equal(T0.AddDays(8), lateConfirmation.ChangedAt);
    }

    [Fact]
    public void Pending_expires_after_14_days()
    {
        var req = NewRequest();
        Assert.False(req.TryExpire(T0.AddDays(13)));
        Assert.True(req.TryExpire(T0.AddDays(14)));
        Assert.Equal(RequestStatus.Expired, req.Status);
    }

    [Fact]
    public void Closing_listing_rejects_only_pending_requests()
    {
        var pending = NewRequest();
        var approved = NewRequest();
        approved.Approve(Giver, T0);

        Assert.True(pending.TryRejectBecauseListingClosed(T0));
        Assert.False(approved.TryRejectBecauseListingClosed(T0));
        Assert.Equal(RequestStatus.Rejected, pending.Status);
        Assert.Equal(RequestStatus.Approved, approved.Status);
    }

    [Fact]
    public void Admin_cancel_of_approved_request_restores_quantity()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 5);
        req.Approve(Giver, T0);
        req.CancelByAdmin(AdminId, "Suspicious", T0);
        Assert.Equal(10, listing.QuantityAvailable);
    }

    [Fact]
    public void Approve_on_deactivated_listing_fails()
    {
        var listing = Listing(10);
        var req = NewRequest(listing, 2);
        listing.IsActive = false;
        Assert.Throws<BusinessRuleException>(() => req.Approve(Giver, T0));
    }

    [Theory]
    [InlineData(RequestStatus.Pending, ViewerRole.Provider, "approve,reject")]
    [InlineData(RequestStatus.Approved, ViewerRole.Provider, "handed-over,cancel")]
    [InlineData(RequestStatus.Pending, ViewerRole.Requester, "cancel")]
    [InlineData(RequestStatus.HandedOver, ViewerRole.Requester, "received,not-received")]
    [InlineData(RequestStatus.Completed, ViewerRole.Requester, "")]
    [InlineData(RequestStatus.HandedOver, ViewerRole.Provider, "")]
    public void Allowed_actions_match_rules(RequestStatus status, ViewerRole role, string expected) =>
        Assert.Equal(expected, string.Join(",", RequestService.AllowedActions(status, role, isAdmin: false)));

    [Fact]
    public void Admin_gets_resolve_action_for_disputes() =>
        Assert.Contains(RequestActions.AdminResolve, RequestService.AllowedActions(RequestStatus.Disputed, ViewerRole.Admin, true));
}
