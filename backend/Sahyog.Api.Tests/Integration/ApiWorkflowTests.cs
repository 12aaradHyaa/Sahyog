using System.Net;
using System.Net.Http.Json;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Auth;
using Sahyog.Api.Features.Requests;
using Sahyog.Api.Features.Resources;

namespace Sahyog.Api.Tests.Integration;

/// <summary>End-to-end API tests against a real SQL Server test database.</summary>
[Collection(ApiCollection.Name)]
public class ApiWorkflowTests(SahyogApiFactory factory)
{
    private readonly TestUsers users = new(factory);

    // Ask for an item and return the created request
    private static async Task<RequestDto> AskAsync(HttpClient asker, int resourceId, int qty = 3)
    {
        var body = new CreateRequestRequest { ResourceId = resourceId, Quantity = qty, Message = "For my family" };
        var response = await asker.PostJsonAsync("/api/requests", body);
        return await response.ReadAsync<RequestDto>();
    }

    // ---------- The main journey ----------

    [Fact]
    public async Task Full_journey_from_listing_to_completed_with_privacy_rules()
    {
        var (giver, giverAuth) = await users.RegisterAsync();
        var (asker, askerAuth) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 10);

        // Logged-out visitors see the listing but no phone number.
        var anonView = await factory.CreateClient().GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Null(anonView!.Provider.Phone);
        Assert.True(anonView.ContactHidden);

        // Logged-in members see the giver's phone, but not an individual's private address.
        var memberView = await asker.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Equal(giverAuth.User.Phone, memberView!.Provider.Phone);
        Assert.Null(memberView.Provider.AddressLine);

        // Find Help search finds it.
        var search = await asker.GetFromJsonAsync<PagedResult<ResourceDto>>("/api/resources?search=Rice", SahyogApiFactory.Json);
        Assert.Contains(search!.Items, r => r.Id == listing.Id);

        // Ask for 3.
        var request = await AskAsync(asker, listing.Id, 3);
        Assert.Equal(RequestStatus.Pending, request.Status);

        // Giver sees the request, but NOT the requester's phone yet.
        var incoming = await giver.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/incoming", SahyogApiFactory.Json);
        var seen = Assert.Single(incoming!.Items, r => r.Id == request.Id);
        Assert.Null(seen.Requester.Phone);
        Assert.Equal(["approve", "reject"], seen.AllowedActions);

        // Approve -> quantity reserved, requester phone shared with the giver.
        var approved = await (await giver.PostJsonAsync($"/api/requests/{request.Id}/approve")).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Approved, approved.Status);
        Assert.Equal(askerAuth.User.Phone, approved.Requester.Phone);
        var afterApprove = await giver.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Equal(7, afterApprove!.QuantityAvailable);

        // Handover and receipt.
        await (await giver.PostJsonAsync($"/api/requests/{request.Id}/handed-over")).ReadAsync<RequestDto>();
        var done = await (await asker.PostJsonAsync($"/api/requests/{request.Id}/received")).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Completed, done.Status);

        // History records every step, with friendly actor names.
        Assert.Equal(
            [RequestStatus.Pending, RequestStatus.Approved, RequestStatus.HandedOver, RequestStatus.Completed],
            done.History!.Select(h => h.ToStatus));
        Assert.Equal("You", done.History!.Last().ChangedBy);

        // It moves to the "closed" list on My Requests.
        var closed = await asker.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/mine?filter=Closed", SahyogApiFactory.Json);
        Assert.Contains(closed!.Items, r => r.Id == request.Id);
    }

    // ---------- Request rules ----------

    [Fact]
    public async Task Duplicate_open_request_and_too_much_quantity_are_refused()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 5);

        var tooMuch = await asker.PostJsonAsync("/api/requests", new CreateRequestRequest { ResourceId = listing.Id, Quantity = 6 });
        Assert.Equal(HttpStatusCode.BadRequest, tooMuch.StatusCode);

        await AskAsync(asker, listing.Id, 2);
        var duplicate = await asker.PostJsonAsync("/api/requests", new CreateRequestRequest { ResourceId = listing.Id, Quantity = 1 });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var own = await giver.PostJsonAsync("/api/requests", new CreateRequestRequest { ResourceId = listing.Id, Quantity = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);
    }

    [Fact]
    public async Task Cannot_approve_more_than_is_left()
    {
        var (giver, _) = await users.RegisterAsync();
        var (a, _) = await users.RegisterAsync();
        var (b, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 5);

        var r1 = await AskAsync(a, listing.Id, 4);
        var r2 = await AskAsync(b, listing.Id, 3);
        await (await giver.PostJsonAsync($"/api/requests/{r1.Id}/approve")).ReadAsync<RequestDto>();

        var second = await giver.PostJsonAsync($"/api/requests/{r2.Id}/approve");
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Editing_from_an_old_version_cannot_undo_a_reservation()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 10);

        // The giver opens the edit form (version A) ...
        var form = await users.ListingAsync(quantity: 10, title: "Rice bags, updated");
        form.Version = listing.Version;

        // ... meanwhile a request for 4 is approved, so 6 are left.
        var request = await AskAsync(asker, listing.Id, 4);
        await (await giver.PostJsonAsync($"/api/requests/{request.Id}/approve")).ReadAsync<RequestDto>();

        // Saving the old form (quantity 10) is refused, and the reservation stays.
        var stale = await giver.PutAsJsonAsync($"/api/resources/{listing.Id}", form, SahyogApiFactory.Json);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        var current = await giver.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Equal(6, current!.QuantityAvailable);

        // With the latest version the edit is saved.
        form.Version = current.Version;
        form.Quantity = 8;
        var saved = await (await giver.PutAsJsonAsync($"/api/resources/{listing.Id}", form, SahyogApiFactory.Json)).ReadAsync<ResourceDto>();
        Assert.Equal(8, saved.QuantityAvailable);
        Assert.Equal("Rice bags, updated", saved.Title);
        Assert.NotEqual(current.Version, saved.Version);
    }

    [Fact]
    public async Task Only_the_owner_can_edit_or_close_a_listing()
    {
        var (giver, _) = await users.RegisterAsync();
        var (other, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver);

        var edit = await other.PutAsJsonAsync($"/api/resources/{listing.Id}", await users.ListingAsync(), SahyogApiFactory.Json);
        var close = await other.PostJsonAsync($"/api/resources/{listing.Id}/deactivate");
        var incoming = await (await other.GetAsync("/api/requests/incoming?filter=All")).ReadAsync<PagedResult<RequestDto>>();

        Assert.Equal(HttpStatusCode.Forbidden, edit.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, close.StatusCode);
        Assert.Empty(incoming.Items);
    }

    [Fact]
    public async Task My_listings_shows_only_my_own_items_but_Find_Help_shows_everyone()
    {
        var (meera, _) = await users.RegisterAsync();
        var (ravi, _) = await users.RegisterAsync();

        // Unique titles so other tests' listings in the shared test database do not interfere.
        var tag = Guid.NewGuid().ToString("N")[..8];
        var meeraItem = await users.CreateListingAsync(meera, title: $"Baby diapers {tag}");
        var raviItem1 = await users.CreateListingAsync(ravi, title: $"School bags {tag}");
        var raviItem2 = await users.CreateListingAsync(ravi, title: $"Blankets {tag}");

        // My listings: each person sees exactly their own items, nobody else's.
        var meeraMine = await meera.GetFromJsonAsync<List<ResourceDto>>("/api/resources/mine", SahyogApiFactory.Json);
        Assert.NotNull(meeraMine);
        Assert.Equal([meeraItem.Id], meeraMine.Select(r => r.Id));
        Assert.All(meeraMine, r => Assert.True(r.IsMine));

        var raviMine = await ravi.GetFromJsonAsync<List<ResourceDto>>("/api/resources/mine", SahyogApiFactory.Json);
        Assert.Equal([raviItem1.Id, raviItem2.Id], raviMine!.Select(r => r.Id).Order());

        // A new member has no listings yet.
        var (newcomer, _) = await users.RegisterAsync();
        var newcomerMine = await newcomer.GetFromJsonAsync<List<ResourceDto>>("/api/resources/mine", SahyogApiFactory.Json);
        Assert.Empty(newcomerMine!);

        // Find Help still shows listings from all givers.
        var search = await meera.GetFromJsonAsync<PagedResult<ResourceDto>>($"/api/resources?search={tag}", SahyogApiFactory.Json);
        Assert.Equal([meeraItem.Id, raviItem1.Id, raviItem2.Id], search!.Items.Select(r => r.Id).Order());
    }

    [Fact]
    public async Task Cancel_after_approval_restores_quantity()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 10);
        var request = await AskAsync(asker, listing.Id, 4);
        await (await giver.PostJsonAsync($"/api/requests/{request.Id}/approve")).ReadAsync<RequestDto>();

        var cancelled = await (await asker.PostJsonAsync($"/api/requests/{request.Id}/cancel", new RequestNote())).ReadAsync<RequestDto>();

        Assert.Equal(RequestStatus.Cancelled, cancelled.Status);
        // After cancelling, the giver no longer sees the requester's phone.
        var giverView = await giver.GetFromJsonAsync<RequestDto>($"/api/requests/{request.Id}", SahyogApiFactory.Json);
        Assert.Null(giverView!.Requester.Phone);
        var listingNow = await giver.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Equal(10, listingNow!.QuantityAvailable);
    }

    [Fact]
    public async Task Members_are_limited_to_five_pending_requests()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        for (var i = 0; i < RequestService.MaxPendingRequestsPerMember; i++)
        {
            var l = await users.CreateListingAsync(giver, title: $"Item {i}");
            await AskAsync(asker, l.Id, 1);
        }
        var extra = await users.CreateListingAsync(giver, title: "One too many");
        var res = await asker.PostJsonAsync("/api/requests", new CreateRequestRequest { ResourceId = extra.Id, Quantity = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Closing_a_listing_keeps_approved_requests_and_their_reserved_quantity()
    {
        var (giver, _) = await users.RegisterAsync();
        var (approvedAsker, _) = await users.RegisterAsync();
        var (pendingAsker, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 10, title: "Listing closed with approved request");

        // One request approved (4 reserved), one still waiting
        var approved = await AskAsync(approvedAsker, listing.Id, 4);
        await (await giver.PostJsonAsync($"/api/requests/{approved.Id}/approve")).ReadAsync<RequestDto>();
        var pending = await AskAsync(pendingAsker, listing.Id, 2);

        await (await giver.PostJsonAsync($"/api/resources/{listing.Id}/deactivate")).ReadAsync<ResourceDto>();

        // Pending one is rejected, approved one carries on, and the reserved 4 are not released
        var pendingAfter = await pendingAsker.GetFromJsonAsync<RequestDto>($"/api/requests/{pending.Id}", SahyogApiFactory.Json);
        var approvedAfter = await approvedAsker.GetFromJsonAsync<RequestDto>($"/api/requests/{approved.Id}", SahyogApiFactory.Json);
        var listingAfter = await giver.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);

        Assert.Equal(RequestStatus.Rejected, pendingAfter!.Status);
        Assert.Equal(RequestStatus.Approved, approvedAfter!.Status);
        Assert.Equal(6, listingAfter!.QuantityAvailable);

        // The approved request can still be completed after the listing is closed
        await (await giver.PostJsonAsync($"/api/requests/{approved.Id}/handed-over")).ReadAsync<RequestDto>();
        var done = await (await approvedAsker.PostJsonAsync($"/api/requests/{approved.Id}/received")).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Completed, done.Status);
    }

    [Fact]
    public async Task Closing_a_listing_rejects_pending_requests_and_hides_it()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, title: "Winter blankets to close");
        var request = await AskAsync(asker, listing.Id, 1);

        await (await giver.PostJsonAsync($"/api/resources/{listing.Id}/deactivate")).ReadAsync<ResourceDto>();

        var after = await asker.GetFromJsonAsync<RequestDto>($"/api/requests/{request.Id}", SahyogApiFactory.Json);
        Assert.Equal(RequestStatus.Rejected, after!.Status);
        var search = await asker.GetFromJsonAsync<PagedResult<ResourceDto>>("/api/resources?search=Winter blankets to close", SahyogApiFactory.Json);
        Assert.DoesNotContain(search!.Items, r => r.Id == listing.Id);
        Assert.Equal(HttpStatusCode.NotFound, (await asker.GetAsync($"/api/resources/{listing.Id}")).StatusCode);
    }

    [Fact]
    public async Task Not_received_goes_to_admin_who_resolves_it()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var admin = await users.AdminAsync();
        var listing = await users.CreateListingAsync(giver);
        var request = await AskAsync(asker, listing.Id, 1);
        await (await giver.PostJsonAsync($"/api/requests/{request.Id}/approve")).ReadAsync<RequestDto>();
        await (await giver.PostJsonAsync($"/api/requests/{request.Id}/handed-over")).ReadAsync<RequestDto>();

        var disputed = await (await asker.PostJsonAsync($"/api/requests/{request.Id}/not-received", new RequestNote { Note = "Nobody came" }))
            .ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Disputed, disputed.Status);

        var review = await admin.GetFromJsonAsync<PagedResult<RequestDto>>("/api/admin/requests?needsReview=true&pageSize=50", SahyogApiFactory.Json);
        Assert.Contains(review!.Items, r => r.Id == request.Id);

        var resolved = await (await admin.PostJsonAsync($"/api/admin/requests/{request.Id}/resolve",
            new { itemWasReceived = false, note = "Giver could not confirm" })).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.ClosedNotReceived, resolved.Status);
        Assert.Equal("Sahyog team", (await asker.GetFromJsonAsync<RequestDto>($"/api/requests/{request.Id}", SahyogApiFactory.Json))!
            .History!.Last().ChangedBy);
    }

    // ---------- My Requests ----------

    [Fact]
    public async Task My_requests_shows_only_my_own_requests_with_the_actions_I_may_take()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asha, _) = await users.RegisterAsync();
        var (ravi, _) = await users.RegisterAsync();
        var (newcomer, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 10);
        var ashaRequest = await AskAsync(asha, listing.Id, 2);
        var raviRequest = await AskAsync(ravi, listing.Id, 1);

        // Each member sees only their own request, with the button they may press now
        var ashaList = await asha.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/mine?filter=All", SahyogApiFactory.Json);
        var mine = Assert.Single(ashaList!.Items);
        Assert.Equal(ashaRequest.Id, mine.Id);
        Assert.Equal(ViewerRole.Requester, mine.ViewerRole);
        Assert.Equal(["cancel"], mine.AllowedActions);
        // Dates come back marked as UTC ("...Z" in the JSON), so the browser shows the right local time
        Assert.Equal(DateTimeKind.Utc, mine.CreatedAt.Kind);
        var raviList = await ravi.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/mine?filter=All", SahyogApiFactory.Json);
        Assert.Equal(raviRequest.Id, Assert.Single(raviList!.Items).Id);

        // A member with no requests gets an empty list
        var newcomerList = await newcomer.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/mine?filter=All", SahyogApiFactory.Json);
        Assert.Empty(newcomerList!.Items);

        // Another member can neither open nor act on Asha's request (404, so they cannot tell it exists)
        Assert.Equal(HttpStatusCode.NotFound, (await ravi.GetAsync($"/api/requests/{ashaRequest.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ravi.PostJsonAsync($"/api/requests/{ashaRequest.Id}/cancel", new RequestNote())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ravi.PostJsonAsync($"/api/requests/{ashaRequest.Id}/received")).StatusCode);

        // After handover the requester may confirm or report a problem, but no longer cancel
        await (await giver.PostJsonAsync($"/api/requests/{ashaRequest.Id}/approve")).ReadAsync<RequestDto>();
        await (await giver.PostJsonAsync($"/api/requests/{ashaRequest.Id}/handed-over")).ReadAsync<RequestDto>();
        var handedOver = await asha.GetFromJsonAsync<RequestDto>($"/api/requests/{ashaRequest.Id}", SahyogApiFactory.Json);
        Assert.Equal(["received", "not-received"], handedOver!.AllowedActions);
        Assert.Equal(DateTimeKind.Utc, handedOver.HandedOverAt!.Value.Kind); // nullable dates are marked as UTC too
        Assert.Equal(HttpStatusCode.Conflict, (await asha.PostJsonAsync($"/api/requests/{ashaRequest.Id}/cancel", new RequestNote())).StatusCode);

        // Only the person who asked can confirm receipt; the giver cannot complete it for them
        Assert.Equal(HttpStatusCode.Forbidden, (await giver.PostJsonAsync($"/api/requests/{ashaRequest.Id}/received")).StatusCode);

        // Cancelling a pending request moves it to the finished list with no buttons left
        var cancelled = await (await ravi.PostJsonAsync($"/api/requests/{raviRequest.Id}/cancel", new RequestNote())).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Cancelled, cancelled.Status);
        Assert.Empty(cancelled.AllowedActions);
        var raviOpen = await ravi.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/mine", SahyogApiFactory.Json);
        Assert.Empty(raviOpen!.Items);
    }

    // ---------- Authorization ----------

    [Fact]
    public async Task Only_the_right_people_can_act_on_a_request()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var (stranger, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver);
        var request = await AskAsync(asker, listing.Id, 1);

        Assert.Equal(HttpStatusCode.Forbidden, (await asker.PostJsonAsync($"/api/requests/{request.Id}/approve")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/requests/{request.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostJsonAsync($"/api/requests/{request.Id}/approve")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await stranger.PutJsonAsync($"/api/resources/{listing.Id}", await users.ListingAsync())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await giver.GetAsync("/api/admin/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/requests/mine")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostJsonAsync("/api/resources", await users.ListingAsync())).StatusCode);
    }

    [Fact]
    public async Task Organisation_must_be_verified_before_giving_and_its_address_is_shown()
    {
        var (org, orgAuth) = await users.RegisterAsync(AccountType.Organisation);
        var (member, _) = await users.RegisterAsync();
        var admin = await users.AdminAsync();
        Assert.Equal(OrganisationStatus.Pending, orgAuth.User.OrganisationStatus);
        Assert.False(orgAuth.User.CanParticipate);

        var before = await org.PostJsonAsync("/api/resources", await users.ListingAsync());
        Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);

        var verify = await admin.PostJsonAsync($"/api/admin/users/{orgAuth.User.Id}/verify-organisation");
        Assert.Equal(HttpStatusCode.NoContent, verify.StatusCode);

        var listing = await users.CreateListingAsync(org);
        var view = await member.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.True(view!.Provider.IsVerified);
        Assert.Equal("Helping Hands NGO", view.Provider.DisplayName);
        Assert.Equal("12 MG Road", view.Provider.AddressLine);
    }

    [Fact]
    public async Task Blocked_user_cannot_log_in_and_their_listings_disappear()
    {
        var (giver, giverAuth) = await users.RegisterAsync();
        var admin = await users.AdminAsync();
        var listing = await users.CreateListingAsync(giver, title: "Listing of blocked user");

        var block = await admin.PostJsonAsync($"/api/admin/users/{giverAuth.User.Id}/block", new { note = "Spam" });
        Assert.Equal(HttpStatusCode.NoContent, block.StatusCode);

        var login = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new LoginRequest { Phone = giverAuth.User.Phone, Password = "password123" });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await giver.GetAsync("/api/me")).StatusCode); // old token no longer works
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/api/resources/{listing.Id}")).StatusCode);
    }

    // ---------- Accounts ----------

    [Fact]
    public async Task Register_validates_input_and_rejects_duplicate_phone()
    {
        var anon = factory.CreateClient();
        var bad = await anon.PostJsonAsync("/api/auth/register", new { fullName = "", phone = "123", password = "short" });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = await bad.Content.ReadAsStringAsync();
        Assert.Contains("mobile number", body);

        var reg = await users.RegistrationAsync();
        (await anon.PostJsonAsync("/api/auth/register", reg)).EnsureSuccessStatusCode();
        reg.Phone = "+91 " + reg.Phone; // same number, different format
        Assert.Equal(HttpStatusCode.Conflict, (await anon.PostJsonAsync("/api/auth/register", reg)).StatusCode);
    }

    [Fact]
    public async Task Login_works_with_any_phone_format_and_rejects_wrong_password()
    {
        var reg = await users.RegistrationAsync();
        var anon = factory.CreateClient();
        (await anon.PostJsonAsync("/api/auth/register", reg)).EnsureSuccessStatusCode();

        var ok = await anon.PostJsonAsync("/api/auth/login", new LoginRequest { Phone = "0" + reg.Phone, Password = "password123" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var wrong = await anon.PostJsonAsync("/api/auth/login", new LoginRequest { Phone = reg.Phone, Password = "nope-nope" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Contains("wrong", await wrong.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Organisation_registration_requires_name_and_address()
    {
        var reg = await users.RegistrationAsync(AccountType.Organisation);
        reg.AddressLine = null;
        var res = await factory.CreateClient().PostJsonAsync("/api/auth/register", reg);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Ping_reports_database_ok()
    {
        var res = await factory.CreateClient().GetStringAsync("/api/ping");
        Assert.Contains("\"database\":\"ok\"", res);
    }
}
