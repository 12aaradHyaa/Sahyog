using System.ComponentModel.DataAnnotations;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Features.Sehat;

/// <summary>What the admin sends when creating or editing an article.</summary>
public class SaveSehatArticleRequest
{
    // Nullable so that a missing category gives a clear message instead of silently becoming the first one.
    // EnumDataType also refuses numbers that are not one of the four categories.
    [Required(ErrorMessage = "Please choose a category.")]
    [EnumDataType(typeof(SehatCategory), ErrorMessage = "Please choose one of the four categories.")]
    public SehatCategory? Category { get; set; }

    [Required(ErrorMessage = "Please write a title.")]
    [StringLength(SehatArticle.TitleMaxLength, MinimumLength = 5, ErrorMessage = "The title must be 5 to 150 letters long.")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Please write the article.")]
    [StringLength(SehatArticle.ContentMaxLength, MinimumLength = 20, ErrorMessage = "The article must be 20 to 10000 letters long.")]
    public string Content { get; set; } = "";
}

/// <summary>One article. PublishedAt is null for a draft.</summary>
public record SehatArticleDto(
    int Id,
    SehatCategory Category,
    string Title,
    string Content,
    DateTime? PublishedAt,
    DateTime UpdatedAt,
    bool IsFeatured);

/// <summary>What the admin editor needs: the article everyone sees now, and the unpublished draft (if any).</summary>
public record SehatAdminViewDto(SehatArticleDto? Featured, SehatArticleDto? Draft);
