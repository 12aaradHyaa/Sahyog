using Sahyog.Api.Domain;

namespace Sahyog.Api.Tests.Unit;

/// <summary>The life of a Sahyog Sehat article: draft -> published (featured) -> replaced.</summary>
public class SehatArticleTests
{
    private static readonly DateTime Monday = new(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc);

    private static SehatArticle Draft() =>
        SehatArticle.CreateDraft(SehatCategory.WellnessTips, "  Drink more water  ", "  Eight glasses a day keeps you fresh.  ", Monday);

    [Fact]
    public void A_new_article_is_a_draft_that_nobody_sees_yet()
    {
        var article = Draft();
        Assert.True(article.IsDraft);
        Assert.False(article.IsFeatured);
        Assert.Null(article.PublishedAt);
        Assert.Equal("Drink more water", article.Title); // spaces trimmed
        Assert.Equal("Eight glasses a day keeps you fresh.", article.Content);
    }

    [Fact]
    public void Publishing_makes_it_the_featured_article_once()
    {
        var article = Draft();
        article.Publish(Monday.AddHours(1));

        Assert.True(article.IsFeatured);
        Assert.Equal(Monday.AddHours(1), article.PublishedAt);
        var again = Assert.Throws<BusinessRuleException>(() => article.Publish(Monday.AddHours(2)));
        Assert.True(again.IsConflict);
    }

    [Fact]
    public void The_featured_article_can_be_edited_but_a_replaced_one_cannot()
    {
        var article = Draft();
        article.Publish(Monday);
        article.Edit(SehatCategory.HomemadeRecipes, "Ragi porridge", "Cook ragi flour in milk for five minutes.", Monday.AddHours(1));
        Assert.Equal(SehatCategory.HomemadeRecipes, article.Category);
        Assert.Equal(Monday.AddHours(1), article.UpdatedAt);

        article.StopFeaturing(Monday.AddDays(7)); // a newer article was published
        Assert.True(article.IsReplaced);
        var edit = Assert.Throws<BusinessRuleException>(() =>
            article.Edit(SehatCategory.WellnessTips, "Changed", "This should not be saved anymore.", Monday.AddDays(8)));
        Assert.True(edit.IsConflict);
    }
}
