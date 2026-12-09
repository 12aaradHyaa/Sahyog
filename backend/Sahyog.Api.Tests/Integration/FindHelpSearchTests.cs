using System.Net;
using System.Net.Http.Json;
using Sahyog.Api.Common;
using Sahyog.Api.Features.ReferenceData;
using Sahyog.Api.Features.Requests;
using Sahyog.Api.Features.Resources;

namespace Sahyog.Api.Tests.Integration;

/// <summary>
/// Find Help search (GET /api/resources): PIN, state and district filters, keyword and category,
/// and which listings are hidden. The test database is shared with other tests, so every search
/// includes a unique word (tag) that only this test's listings have in their title.
/// </summary>
[Collection(ApiCollection.Name)]
public class FindHelpSearchTests(SahyogApiFactory factory)
{
    private readonly TestUsers users = new(factory);

    private record Listings(string Tag, ResourceDto Aliganj, ResourceDto IndiraNagar, ResourceDto GomtiNagar,
        ResourceDto Kanpur, ResourceDto Mumbai, (int StateId, int DistrictId) Lucknow, (int StateId, int DistrictId) Mumbai2);

    /// <summary>Five listings: three Lucknow PIN codes, one elsewhere in Uttar Pradesh, one in Maharashtra.</summary>
    private async Task<Listings> CreateListingsAsync()
    {
        var (giver, _) = await users.RegisterAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var lucknow = await users.LocationAsync("Uttar Pradesh", "Lucknow");
        var kanpur = await users.LocationAsync("Uttar Pradesh", "Kanpur Nagar");
        var mumbai = await users.LocationAsync("Maharashtra", "Mumbai City");
        return new Listings(tag,
            await users.CreateListingAsync(giver, title: $"Rice {tag}", location: lucknow, area: "Aliganj", pinCode: "226024"),
            await users.CreateListingAsync(giver, title: $"Jackets {tag}", location: lucknow, area: "Indira Nagar", pinCode: "226016"),
            await users.CreateListingAsync(giver, title: $"ORS sachets {tag}", location: lucknow, area: "Gomti Nagar", pinCode: "226010"),
            await users.CreateListingAsync(giver, title: $"Blankets {tag}", location: kanpur, area: "Swaroop Nagar", pinCode: "208002"),
            await users.CreateListingAsync(giver, title: $"Uniforms {tag}", location: mumbai, area: "Andheri East", pinCode: "400069"),
            lucknow, mumbai);
    }

    /// <summary>Ids found by a search for the tag plus the given filters (sorted).</summary>
    private static async Task<int[]> FindAsync(HttpClient client, string tag, string filters = "")
    {
        var page = await client.GetFromJsonAsync<PagedResult<ResourceDto>>($"/api/resources?search={tag}{filters}", SahyogApiFactory.Json);
        return page!.Items.Select(r => r.Id).Order().ToArray();
    }

    [Fact]
    public async Task Visitors_and_members_both_see_every_location_by_default()
    {
        var l = await CreateListingsAsync();
        var all = new[] { l.Aliganj.Id, l.IndiraNagar.Id, l.GomtiNagar.Id, l.Kanpur.Id, l.Mumbai.Id }.Order().ToArray();

        // No login needed, and no location is applied unless one is asked for.
        Assert.Equal(all, await FindAsync(factory.CreateClient(), l.Tag));
        // A member from Lucknow gets exactly the same results: the profile location is not a filter.
        var (member, _) = await users.RegisterAsync();
        Assert.Equal(all, await FindAsync(member, l.Tag));
    }

    [Theory]
    [InlineData("226024", "Aliganj")]
    [InlineData("226016", "IndiraNagar")]
    [InlineData("226010", "GomtiNagar")]
    public async Task PIN_search_returns_only_listings_with_exactly_that_PIN(string pin, string expected)
    {
        var l = await CreateListingsAsync();
        var expectedId = expected switch
        {
            "Aliganj" => l.Aliganj.Id,
            "IndiraNagar" => l.IndiraNagar.Id,
            _ => l.GomtiNagar.Id,
        };

        // The other two Lucknow PIN codes (same district) are not included.
        Assert.Equal([expectedId], await FindAsync(factory.CreateClient(), l.Tag, $"&pinCode={pin}"));
    }

    [Fact]
    public async Task A_valid_PIN_with_no_listings_returns_an_empty_page()
    {
        var l = await CreateListingsAsync();
        Assert.Empty(await FindAsync(factory.CreateClient(), l.Tag, "&pinCode=226011"));
    }

    [Theory]
    [InlineData("2260")]      // too short
    [InlineData("026024")]    // Indian PIN codes do not start with 0
    [InlineData("22602A")]    // not only digits
    public async Task An_invalid_PIN_is_refused_with_a_message(string pin)
    {
        var res = await factory.CreateClient().GetAsync($"/api/resources?pinCode={pin}");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("6-digit PIN code", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PIN_and_state_or_district_together_are_refused()
    {
        var l = await CreateListingsAsync();
        var anon = factory.CreateClient();

        var withState = await anon.GetAsync($"/api/resources?pinCode=226024&stateId={l.Lucknow.StateId}");
        var withDistrict = await anon.GetAsync($"/api/resources?pinCode=226024&districtId={l.Lucknow.DistrictId}");

        Assert.Equal(HttpStatusCode.BadRequest, withState.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withDistrict.StatusCode);
        Assert.Contains("not both", await withState.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task State_and_district_filters_use_the_listing_location()
    {
        var l = await CreateListingsAsync();
        var anon = factory.CreateClient();
        var lucknowIds = new[] { l.Aliganj.Id, l.IndiraNagar.Id, l.GomtiNagar.Id }.Order().ToArray();

        // A state: every district in it (Lucknow and Kanpur Nagar)
        Assert.Equal(lucknowIds.Append(l.Kanpur.Id).Order(), await FindAsync(anon, l.Tag, $"&stateId={l.Lucknow.StateId}"));
        // A district alone, or with its state: only that district
        Assert.Equal(lucknowIds, await FindAsync(anon, l.Tag, $"&districtId={l.Lucknow.DistrictId}"));
        Assert.Equal(lucknowIds, await FindAsync(anon, l.Tag, $"&stateId={l.Lucknow.StateId}&districtId={l.Lucknow.DistrictId}"));
        // A district that is not in the chosen state finds nothing (they are not mixed up)
        Assert.Empty(await FindAsync(anon, l.Tag, $"&stateId={l.Mumbai2.StateId}&districtId={l.Lucknow.DistrictId}"));
        // The giver's profile is in Lucknow too, but the Mumbai listing is found under Maharashtra
        Assert.Equal([l.Mumbai.Id], await FindAsync(anon, l.Tag, $"&stateId={l.Mumbai2.StateId}"));
    }

    [Fact]
    public async Task Keyword_and_category_work_together_with_a_location()
    {
        var l = await CreateListingsAsync();
        var anon = factory.CreateClient();
        var categories = await anon.GetFromJsonAsync<List<CategoryDto>>("/api/categories", SahyogApiFactory.Json);
        var food = categories!.First(c => c.Name == "Food").Id;
        var clothes = categories!.First(c => c.Name == "Clothes").Id;

        // All test listings are "Food"; the keyword narrows it to one
        Assert.Equal([l.Aliganj.Id], await FindAsync(anon, $"Rice {l.Tag}", $"&categoryId={food}&districtId={l.Lucknow.DistrictId}"));
        Assert.Equal([l.GomtiNagar.Id], await FindAsync(anon, $"sachets {l.Tag}", $"&categoryId={food}&pinCode=226010"));
        // Another category finds nothing, even with a matching place
        Assert.Empty(await FindAsync(anon, l.Tag, $"&categoryId={clothes}&pinCode=226010"));
    }

    [Fact]
    public async Task Listings_with_nothing_left_are_hidden()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var listing = await users.CreateListingAsync(giver, quantity: 2, title: $"Last two bags {tag}");
        Assert.Equal([listing.Id], await FindAsync(factory.CreateClient(), tag));

        // Approving a request for both reserves everything: 0 left, so Find Help no longer shows it
        var request = await (await asker.PostJsonAsync("/api/requests", new CreateRequestRequest { ResourceId = listing.Id, Quantity = 2 }))
            .ReadAsync<RequestDto>();
        await (await giver.PostJsonAsync($"/api/requests/{request.Id}/approve")).ReadAsync<RequestDto>();

        Assert.Empty(await FindAsync(factory.CreateClient(), tag));
        Assert.Empty(await FindAsync(factory.CreateClient(), tag, "&pinCode=226010"));
    }
}
