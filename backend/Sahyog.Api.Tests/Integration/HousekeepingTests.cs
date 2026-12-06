using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Requests;
using Sahyog.Api.Infrastructure.BackgroundJobs;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Tests.Integration;

/// <summary>
/// The hourly housekeeping job (RequestHousekeeping) against the real test database.
/// Requests are created through the API, then only their dates are moved into the past
/// in Sahyog_Tests, so we do not have to wait 14 or 7 real days.
/// </summary>
[Collection(ApiCollection.Name)]
public class HousekeepingTests(SahyogApiFactory factory)
{
    private readonly TestUsers users = new(factory);

    [Fact]
    public async Task Overdue_requests_change_status_and_recent_ones_stay_the_same()
    {
        var (giver, _) = await users.RegisterAsync();
        var (asker, _) = await users.RegisterAsync();

        var overduePending = await CreatePendingAsync(giver, asker);
        var recentPending = await CreatePendingAsync(giver, asker);
        var overdueHandedOver = await CreateHandedOverAsync(giver, asker);
        var recentHandedOver = await CreateHandedOverAsync(giver, asker);

        // Pending limit is 14 days, handed-over limit is 7 days.
        // Overdue ones are just past the limit, recent ones are one day short of it.
        await MoveCreatedAtBackAsync(overduePending, TimeSpan.FromDays(15));
        await MoveCreatedAtBackAsync(recentPending, TimeSpan.FromDays(13));
        await MoveHandedOverAtBackAsync(overdueHandedOver, TimeSpan.FromDays(8));
        await MoveHandedOverAtBackAsync(recentHandedOver, TimeSpan.FromDays(6));

        // Run the job once, the same way the background worker does.
        int changed;
        await using (var scope = factory.Services.CreateAsyncScope())
            changed = await scope.ServiceProvider.GetRequiredService<RequestHousekeeping>().RunAsync();

        // Only the two overdue requests were changed.
        Assert.Equal(2, changed);
        Assert.Equal(RequestStatus.Expired, (await GetAsync(asker, overduePending)).Status);
        Assert.Equal(RequestStatus.Unconfirmed, (await GetAsync(asker, overdueHandedOver)).Status);
        Assert.Equal(RequestStatus.Pending, (await GetAsync(asker, recentPending)).Status);
        Assert.Equal(RequestStatus.HandedOver, (await GetAsync(asker, recentHandedOver)).Status);

        // The automatic change is recorded in the history with its reason.
        var expired = await GetAsync(asker, overduePending);
        Assert.Equal(RequestStatus.Expired, expired.History!.Last().ToStatus);
    }

    // ---------- helpers ----------

    // A new listing per request, because a member may only have one open request per item.
    private async Task<int> CreatePendingAsync(HttpClient giver, HttpClient asker)
    {
        var listing = await users.CreateListingAsync(giver, quantity: 10);
        var body = new CreateRequestRequest { ResourceId = listing.Id, Quantity = 1, Message = "For my family" };
        var request = await (await asker.PostJsonAsync("/api/requests", body)).ReadAsync<RequestDto>();
        return request.Id;
    }

    private async Task<int> CreateHandedOverAsync(HttpClient giver, HttpClient asker)
    {
        var id = await CreatePendingAsync(giver, asker);
        await (await giver.PostJsonAsync($"/api/requests/{id}/approve")).ReadAsync<RequestDto>();
        await (await giver.PostJsonAsync($"/api/requests/{id}/handed-over")).ReadAsync<RequestDto>();
        return id;
    }

    // Changes one date column of one request in the test database (never "Sahyog", see SahyogApiFactory).
    private async Task MoveCreatedAtBackAsync(int requestId, TimeSpan age)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var past = DateTime.UtcNow - age;
        await db.Requests.Where(r => r.Id == requestId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedAt, past));
    }

    private async Task MoveHandedOverAtBackAsync(int requestId, TimeSpan age)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        DateTime? past = DateTime.UtcNow - age;
        await db.Requests.Where(r => r.Id == requestId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.HandedOverAt, past));
    }

    private static async Task<RequestDto> GetAsync(HttpClient client, int requestId) =>
        (await client.GetFromJsonAsync<RequestDto>($"/api/requests/{requestId}", SahyogApiFactory.Json))!;
}
