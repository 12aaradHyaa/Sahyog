using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Infrastructure.BackgroundJobs;

/// <summary>
/// Automatic status changes:
///  - Pending for 14 days with no reply -> Expired.
///  - Handed over but not confirmed within 7 days -> Unconfirmed (admin reviews it).
/// </summary>
public class RequestHousekeeping(AppDbContext db, TimeProvider clock, ILogger<RequestHousekeeping> logger)
{
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var expireBefore = now - ResourceRequest.PendingExpiry;
        var unconfirmBefore = now - ResourceRequest.ConfirmationWindow;

        // Find requests that have waited too long (at most 500 per run to keep each run small).
        // Ordered by Id (an increasing identity number) so the oldest requests are handled first
        // and each run picks a predictable batch; any left over are handled in the next run.
        var overdueRequests = await db.Requests
            .Include(r => r.History)
            .Where(r => (r.Status == RequestStatus.Pending && r.CreatedAt <= expireBefore) ||
                        (r.Status == RequestStatus.HandedOver && r.HandedOverAt <= unconfirmBefore))
            .OrderBy(r => r.Id)
            .Take(500)
            .ToListAsync(ct);

        // Each request knows its own rule: pending ones expire, handed-over ones become Unconfirmed
        var changed = 0;
        foreach (var request in overdueRequests)
        {
            if (request.TryExpire(now) || request.TryMarkUnconfirmed(now))
                changed++;
        }

        if (changed > 0)
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Housekeeping updated {Count} requests", changed);
        }
        return changed;
    }
}

/// <summary>
/// Runs <see cref="RequestHousekeeping"/> shortly after startup and then every hour.
/// A BackgroundService lives as long as the app (a singleton), but AppDbContext is made for one
/// short unit of work (scoped). So each run creates its own scope, gets a fresh RequestHousekeeping
/// and DbContext from it, and disposes them afterwards. Using one DbContext for days would keep
/// every loaded row in memory and is not thread-safe.
/// Limitation: assumes one API instance; with several, each would run the job (still safe, just repeated).
/// </summary>
public class RequestHousekeepingWorker(IServiceScopeFactory scopes, ILogger<RequestHousekeepingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait a little so startup (migrations, seeding) finishes first. stoppingToken ends the
        // loop cleanly when the app shuts down.
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RequestHousekeeping>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Request housekeeping failed; will retry next hour");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
