namespace Sahyog.Api.Domain;

/// <summary>The four kinds of Sahyog Sehat article. Stored as text, e.g. "WellnessTips".</summary>
public enum SehatCategory
{
    HomemadeRecipes,
    HealthFactsAndNews,
    InspiringStories,
    WellnessTips,
}

/// <summary>
/// A Sahyog Sehat article written by an admin.
///
/// Life of an article:
/// 1. Created as a draft (PublishedAt = null). Only admins can see it.
/// 2. Published: it becomes the one featured article that everyone sees (IsFeatured = true).
/// 3. Replaced: when the next article is published, this one stops being featured.
///    It is kept in the database but nobody sees it and it can no longer be changed.
///
/// The service makes sure only one article is featured; the database also has a
/// unique index for that (see AppDbContext).
/// </summary>
public class SehatArticle
{
    public const int TitleMaxLength = 150;
    public const int ContentMaxLength = 10_000;

    public int Id { get; set; }
    public SehatCategory Category { get; set; }
    public string Title { get; set; } = "";

    /// <summary>Plain text. Line breaks are kept; HTML is not used.</summary>
    public string Content { get; set; } = "";

    /// <summary>Null while it is a draft.</summary>
    public DateTime? PublishedAt { get; set; }

    /// <summary>True for the one article everyone sees right now.</summary>
    public bool IsFeatured { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public bool IsDraft => PublishedAt is null;

    /// <summary>A replaced article was published once but is no longer the featured one.</summary>
    public bool IsReplaced => PublishedAt is not null && !IsFeatured;

    public static SehatArticle CreateDraft(SehatCategory category, string title, string content, DateTime now)
    {
        var article = new SehatArticle { CreatedAt = now };
        article.SetText(category, title, content, now);
        return article;
    }

    /// <summary>Change the draft, or the featured article (changes show to everyone at once).</summary>
    public void Edit(SehatCategory category, string title, string content, DateTime now)
    {
        if (IsReplaced)
            throw new BusinessRuleException(
                "This article has been replaced by a newer one and can no longer be changed.", isConflict: true);
        SetText(category, title, content, now);
    }

    /// <summary>Makes this draft the featured article. The service un-features the previous one first.</summary>
    public void Publish(DateTime now)
    {
        EnsureCanPublish();
        PublishedAt = now;
        IsFeatured = true;
        UpdatedAt = now;
    }

    /// <summary>Only a draft can be published (checked before anything is changed).</summary>
    public void EnsureCanPublish()
    {
        if (!IsDraft)
            throw new BusinessRuleException("This article has already been published.", isConflict: true);
    }

    /// <summary>Called on the old featured article when a new one is published.</summary>
    public void StopFeaturing(DateTime now)
    {
        IsFeatured = false;
        UpdatedAt = now;
    }

    private void SetText(SehatCategory category, string title, string content, DateTime now)
    {
        Category = category;
        Title = title.Trim();
        Content = content.Trim();
        UpdatedAt = now;
    }
}
