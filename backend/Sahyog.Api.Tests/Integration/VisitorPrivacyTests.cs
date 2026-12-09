using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Auth;
using Sahyog.Api.Features.Requests;
using Sahyog.Api.Features.Resources;

namespace Sahyog.Api.Tests.Integration;

/// <summary>
/// "Anyone can discover help, but only eligible logged-in users can request help or see contact details."
/// These tests read the RAW JSON the API sends, so they prove the phone and address are not in the
/// response at all (not merely hidden by the Angular page).
/// </summary>
[Collection(ApiCollection.Name)]
public class VisitorPrivacyTests(SahyogApiFactory factory)
{
    private readonly TestUsers users = new(factory);

    private const string ProfileAddress = "Flat 9, Secret Lane";
    private const string PickupAddress = "House 22, Pickup Street";

    /// <summary>Registers an individual giver with the given "show my full address" choice.</summary>
    private async Task<(HttpClient Client, AuthResponse Auth)> RegisterGiverAsync(bool showFullAddress)
    {
        var form = await users.RegistrationAsync();
        form.AddressLine = ProfileAddress;
        form.ShowFullAddress = showFullAddress;
        var auth = await (await factory.CreateClient().PostJsonAsync("/api/auth/register", form)).ReadAsync<AuthResponse>();
        return (factory.CreateClient(auth.Token), auth);
    }

    /// <summary>A listing with its own pickup address, and a unique word in the title for searching.</summary>
    private async Task<(ResourceDto Listing, string Tag)> CreateListingAsync(HttpClient giver)
    {
        var tag = Guid.NewGuid().ToString("N")[..8];
        var form = await users.ListingAsync(quantity: 5, title: $"Rice {tag}");
        form.AddressLine = PickupAddress;
        var listing = await (await giver.PostJsonAsync("/api/resources", form)).ReadAsync<ResourceDto>();
        return (listing, tag);
    }

    /// <summary>The last 10 digits of a phone number, as they would appear in any format.</summary>
    private static string Digits(string phone) => phone[^10..];

    /// <summary>A client that sends a made-up token (as someone trying to fake a login would).</summary>
    private HttpClient ForgedClient()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-real-token");
        return client;
    }

    [Fact]
    public async Task Visitors_can_browse_and_open_listings_but_receive_no_contact_details()
    {
        var (giver, giverAuth) = await RegisterGiverAsync(showFullAddress: true);
        var (listing, tag) = await CreateListingAsync(giver);
        var phoneDigits = Digits(giverAuth.User.Phone);

        foreach (var visitor in new[] { factory.CreateClient(), ForgedClient() })
        {
            // List and details both work without a login...
            var listRes = await visitor.GetAsync($"/api/resources?search={tag}");
            var detailsRes = await visitor.GetAsync($"/api/resources/{listing.Id}");
            Assert.Equal(HttpStatusCode.OK, listRes.StatusCode);
            Assert.Equal(HttpStatusCode.OK, detailsRes.StatusCode);

            foreach (var json in new[] { await listRes.Content.ReadAsStringAsync(), await detailsRes.Content.ReadAsStringAsync() })
            {
                // ...with the public discovery information...
                Assert.Contains($"Rice {tag}", json);
                Assert.Contains("Gomti Nagar", json);
                Assert.Contains("226010", json);
                Assert.Contains("Lucknow", json);
                Assert.Contains("Uttar Pradesh", json);
                // ...but the phone number and both addresses are not in the response at all.
                Assert.DoesNotContain(phoneDigits, json);
                Assert.DoesNotContain(PickupAddress, json);
                Assert.DoesNotContain(ProfileAddress, json);
            }

            var details = await detailsRes.ReadAsync<ResourceDto>();
            Assert.True(details.ContactHidden);
            Assert.Null(details.Provider.Phone);
            Assert.Null(details.Provider.AddressLine);
        }

        // A logged-in member sees the phone, and the pickup address because this giver chose to share it.
        var (member, _) = await users.RegisterAsync();
        var memberView = await member.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.False(memberView!.ContactHidden);
        Assert.Equal(giverAuth.User.Phone, memberView.Provider.Phone);
        Assert.Equal(PickupAddress, memberView.Provider.AddressLine);
    }

    [Fact]
    public async Task An_individual_who_hides_their_address_shows_only_the_phone_to_members()
    {
        var (giver, giverAuth) = await RegisterGiverAsync(showFullAddress: false);
        var (listing, _) = await CreateListingAsync(giver);
        var (member, _) = await users.RegisterAsync();

        var res = await member.GetAsync($"/api/resources/{listing.Id}");
        var json = await res.Content.ReadAsStringAsync();
        var view = await res.ReadAsync<ResourceDto>();

        Assert.Equal(giverAuth.User.Phone, view.Provider.Phone);
        Assert.Null(view.Provider.AddressLine);
        Assert.DoesNotContain(PickupAddress, json);
        Assert.DoesNotContain(ProfileAddress, json);
        // The general locality stays visible so people know roughly where it is
        Assert.Equal("Gomti Nagar", view.Area);

        // The giver still sees their own address
        var own = await giver.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Equal(PickupAddress, own!.Provider.AddressLine);
    }

    [Fact]
    public async Task Visitors_cannot_create_or_open_requests_but_members_can_ask()
    {
        var (giver, _) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 5);
        var body = new CreateRequestRequest { ResourceId = listing.Id, Quantity = 1, Message = "For my family" };

        // No login, or a made-up token: 401, and nothing is created
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().PostJsonAsync("/api/requests", body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ForgedClient().PostJsonAsync("/api/requests", body)).StatusCode);
        var incoming = await giver.GetFromJsonAsync<PagedResult<RequestDto>>("/api/requests/incoming", SahyogApiFactory.Json);
        Assert.Empty(incoming!.Items);

        // A logged-in member can ask
        var (member, _) = await users.RegisterAsync();
        var created = await (await member.PostJsonAsync("/api/requests", body)).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Pending, created.Status);

        // Visitors cannot open a request by guessing its number (it holds both people's details)
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/requests/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await ForgedClient().GetAsync($"/api/requests/{created.Id}")).StatusCode);
    }

    [Fact]
    public async Task An_organisation_waiting_for_verification_cannot_ask_or_see_contacts_until_verified()
    {
        var (giver, giverAuth) = await users.RegisterAsync();
        var listing = await users.CreateListingAsync(giver, quantity: 5);
        var (org, orgAuth) = await users.RegisterAsync(AccountType.Organisation);
        var body = new CreateRequestRequest { ResourceId = listing.Id, Quantity = 1 };

        // Waiting: logged in, but treated like a visitor for contact details, and may not ask (403)
        var res = await org.GetAsync($"/api/resources/{listing.Id}");
        Assert.DoesNotContain(Digits(giverAuth.User.Phone), await res.Content.ReadAsStringAsync());
        Assert.True((await res.ReadAsync<ResourceDto>()).ContactHidden);
        Assert.Equal(HttpStatusCode.Forbidden, (await org.PostJsonAsync("/api/requests", body)).StatusCode);

        // After an admin verifies it, the same token works for both (the server reads the status from the database)
        var admin = await users.AdminAsync();
        await admin.PostJsonAsync($"/api/admin/users/{orgAuth.User.Id}/verify-organisation");
        var after = await org.GetFromJsonAsync<ResourceDto>($"/api/resources/{listing.Id}", SahyogApiFactory.Json);
        Assert.Equal(giverAuth.User.Phone, after!.Provider.Phone);
        var created = await (await org.PostJsonAsync("/api/requests", body)).ReadAsync<RequestDto>();
        Assert.Equal(RequestStatus.Pending, created.Status);
    }
}
