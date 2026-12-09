using System.Net;
using System.Net.Http.Json;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Sehat;

namespace Sahyog.Api.Tests.Integration;

/// <summary>
/// Sahyog Sehat API against the real test database: who may read and write, server validation,
/// and publishing (one featured article, drafts never shown to members).
/// Only the publishing test publishes, so it always leaves no draft behind for the others.
/// </summary>
[Collection(ApiCollection.Name)]
public class SehatTests(SahyogApiFactory factory)
{
    private readonly TestUsers users = new(factory);

    private static object Article(string title, string category = "WellnessTips") => new
    {
        category,
        title,
        content = "Walk for twenty minutes after dinner. It helps digestion and sleep.",
    };

    /// <summary>GET /api/sehat/current as anyone; null when nothing is published (204).</summary>
    private async Task<SehatArticleDto?> CurrentAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/sehat/current");
        if (response.StatusCode == HttpStatusCode.NoContent) return null;
        return await response.ReadAsync<SehatArticleDto>();
    }

    [Fact]
    public async Task Publishing_replaces_the_featured_article_and_drafts_stay_hidden()
    {
        var admin = await users.AdminAsync();
        var (member, _) = await users.RegisterAsync();
        var visitor = factory.CreateClient();

        // 1. A draft is saved but members and visitors do not see it
        var draft = await (await admin.PostJsonAsync("/api/admin/sehat", Article("Sleep well this winter"))).ReadAsync<SehatArticleDto>();
        Assert.Null(draft.PublishedAt);
        Assert.NotEqual(draft.Id, (await CurrentAsync(member))?.Id);
        Assert.NotEqual(draft.Id, (await CurrentAsync(visitor))?.Id);

        // Only one draft at a time
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostJsonAsync("/api/admin/sehat", Article("A second draft"))).StatusCode);

        // The admin editor sees the draft
        var view = await admin.GetFromJsonAsync<SehatAdminViewDto>("/api/admin/sehat", SahyogApiFactory.Json);
        Assert.Equal(draft.Id, view!.Draft!.Id);

        // 2. Publish: everyone now sees it, with a published date and its category
        var published = await (await admin.PostJsonAsync($"/api/admin/sehat/{draft.Id}/publish")).ReadAsync<SehatArticleDto>();
        Assert.True(published.IsFeatured);
        var seen = await CurrentAsync(visitor);
        Assert.Equal(draft.Id, seen!.Id);
        Assert.Equal(SehatCategory.WellnessTips, seen.Category);
        Assert.Equal(DateTimeKind.Utc, seen.PublishedAt!.Value.Kind);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostJsonAsync($"/api/admin/sehat/{draft.Id}/publish")).StatusCode);

        // 3. Editing the featured article changes it for everyone at once
        await (await admin.PutJsonAsync($"/api/admin/sehat/{draft.Id}", Article("Sleep well this winter (updated)"))).ReadAsync<SehatArticleDto>();
        Assert.Equal("Sleep well this winter (updated)", (await CurrentAsync(member))!.Title);

        // 4. Publishing the next article replaces it: exactly one featured article
        var next = await (await admin.PostJsonAsync("/api/admin/sehat", Article("Moong dal khichdi", "HomemadeRecipes"))).ReadAsync<SehatArticleDto>();
        await (await admin.PostJsonAsync($"/api/admin/sehat/{next.Id}/publish")).ReadAsync<SehatArticleDto>();
        var now = await CurrentAsync(member);
        Assert.Equal(next.Id, now!.Id);
        Assert.Equal(SehatCategory.HomemadeRecipes, now.Category);
        view = await admin.GetFromJsonAsync<SehatAdminViewDto>("/api/admin/sehat", SahyogApiFactory.Json);
        Assert.Equal(next.Id, view!.Featured!.Id);
        Assert.Null(view.Draft);

        // The replaced article can no longer be changed
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutJsonAsync($"/api/admin/sehat/{draft.Id}", Article("Too late"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutJsonAsync("/api/admin/sehat/999999", Article("Missing article"))).StatusCode);
    }

    [Fact]
    public async Task Only_admins_can_write_and_publish()
    {
        var (member, _) = await users.RegisterAsync();
        var visitor = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/admin/sehat")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostJsonAsync("/api/admin/sehat", Article("Member article"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutJsonAsync("/api/admin/sehat/1", Article("Member edit"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostJsonAsync("/api/admin/sehat/1/publish")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/admin/sehat")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PostJsonAsync("/api/admin/sehat", Article("Visitor article"))).StatusCode);

        // Reading the featured article needs no login
        var current = await visitor.GetAsync("/api/sehat/current");
        Assert.True(current.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task The_server_checks_category_title_and_content()
    {
        var admin = await users.AdminAsync();

        async Task<string> Refused(object body)
        {
            var response = await admin.PostJsonAsync("/api/admin/sehat", body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }

        const string content = "Walk for twenty minutes after dinner. It helps digestion and sleep.";
        Assert.Contains("Please choose a category.", await Refused(new { title = "Good title", content }));
        Assert.Contains("Please choose one of the four categories.", await Refused(new { category = 9, title = "Good title", content }));
        await Refused(new { category = "Gossip", title = "Good title", content });
        Assert.Contains("Please write a title.", await Refused(new { category = "InspiringStories", title = "   ", content }));
        Assert.Contains("The title must be 5 to 150 letters long.", await Refused(new { category = "InspiringStories", title = new string('a', 151), content }));
        Assert.Contains("The article must be 20 to 10000 letters long.", await Refused(new { category = "InspiringStories", title = "Good title", content = "Too short" }));

        // Nothing was saved: the editor has no draft from these attempts
        var view = await admin.GetFromJsonAsync<SehatAdminViewDto>("/api/admin/sehat", SahyogApiFactory.Json);
        Assert.Null(view!.Draft);
    }
}
