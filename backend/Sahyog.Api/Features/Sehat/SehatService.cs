using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;
using Sahyog.Api.Infrastructure.Data;
using Sahyog.Api.Common;

namespace Sahyog.Api.Features.Sehat;

/// <summary>
/// Sahyog Sehat: one featured article at a time.
/// Everyone can read the featured article. Only admins (checked by [Authorize(Roles = Admin)]
/// on SehatAdminController) can write drafts, edit and publish. The rules for drafts and
/// published articles live in <see cref="SehatArticle"/>.
/// </summary>
public class SehatService(AppDbContext db, CurrentUser currentUser, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>The article everyone sees, or null if nothing has been published yet. Drafts are never returned.</summary>
    public async Task<SehatArticleDto?> GetFeaturedAsync(CancellationToken ct)
    {
        // AsNoTracking: we only read and return this row, so EF Core does not need to watch it for
        // changes. Slightly faster, and it cannot be saved by accident. Methods that change an
        // article (UpdateAsync, PublishAsync) load it WITH tracking so SaveChanges sees the change.
        var article = await db.SehatArticles.AsNoTracking().FirstOrDefaultAsync(a => a.IsFeatured, ct);
        return article is null ? null : ToDto(article);
    }

    /// <summary>Admin editor: the featured article and the newest unpublished draft.</summary>
    public async Task<SehatAdminViewDto> GetAdminViewAsync(CancellationToken ct)
    {
        await currentUser.GetAsync(ct); // also refuses a blocked account
        var featured = await db.SehatArticles.AsNoTracking().FirstOrDefaultAsync(a => a.IsFeatured, ct);
        var draft = await FindDraftAsync(ct);
        return new SehatAdminViewDto(
            featured is null ? null : ToDto(featured),
            draft is null ? null : ToDto(draft));
    }

    /// <summary>Saves a new draft. Only one draft at a time keeps the editor simple.</summary>
    public async Task<SehatArticleDto> CreateDraftAsync(SaveSehatArticleRequest req, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        if (await FindDraftAsync(ct) is not null)
            throw new BusinessRuleException(
                "There is already an unpublished draft. Please edit or publish it first.", isConflict: true);

        var article = SehatArticle.CreateDraft(req.Category!.Value, req.Title, req.Content, Now);
        db.SehatArticles.Add(article);
        await db.SaveChangesAsync(ct);
        return ToDto(article);
    }

    /// <summary>Edits the draft or the featured article. Replaced articles cannot be changed (checked in the domain).</summary>
    public async Task<SehatArticleDto> UpdateAsync(int id, SaveSehatArticleRequest req, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        var article = await FindAsync(id, ct);
        article.Edit(req.Category!.Value, req.Title, req.Content, Now);
        await db.SaveChangesAsync(ct);
        return ToDto(article);
    }

    /// <summary>
    /// Publishes a draft. It becomes the featured article and the previous featured article
    /// stops being shown. Both steps run in one database transaction, so members never see
    /// two featured articles, and if anything fails nothing changes.
    /// </summary>
    public async Task<SehatArticleDto> PublishAsync(int id, CancellationToken ct)
    {
        await currentUser.GetAsync(ct);
        var article = await FindAsync(id, ct);
        article.EnsureCanPublish(); // refuses an article that was already published

        var previous = await db.SehatArticles.FirstOrDefaultAsync(a => a.IsFeatured && a.Id != id, ct);

        // The database allows only one featured article (unique index), so the old one must be
        // saved as "not featured" before the new one is saved as "featured". Two saves inside one
        // transaction. EF Core's retry setting requires running a transaction through its
        // "execution strategy".
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (previous is not null)
            {
                previous.StopFeaturing(Now);
                await db.SaveChangesAsync(ct);
            }
            article.Publish(Now);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        });
        // If two admins publish at the same moment, the unique index makes one of them fail with a
        // friendly 409 (see ApiExceptionHandler) and their transaction is rolled back.
        return ToDto(article);
    }

    // ---- helpers ----

    private async Task<SehatArticle> FindAsync(int id, CancellationToken ct) =>
        await db.SehatArticles.FirstOrDefaultAsync(a => a.Id == id, ct)
        ?? throw new NotFoundException("This article could not be found.");

    private Task<SehatArticle?> FindDraftAsync(CancellationToken ct) =>
        db.SehatArticles.AsNoTracking()
            .Where(a => a.PublishedAt == null)
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync(ct);

    private static SehatArticleDto ToDto(SehatArticle a) =>
        new(a.Id, a.Category, a.Title, a.Content, a.PublishedAt, a.UpdatedAt, a.IsFeatured);
}
