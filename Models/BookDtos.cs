using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BookSite.Web.Models;

public sealed record BookSearchRequest(
    string? Text,
    List<string>? Genres,
    int Page = 1,
    int PageSize = 20,
    string? Language = "tr" // Varsayılanı Türkçe
);

public sealed record BookDto(
    string ExternalId,
    string Title,
    string? Author,
    string? Description,
    int? Year,
    IReadOnlyList<string> Genres,
    float? AverageRating,
    string? ThumbnailUrl
);

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items, int Total, int Page, int PageSize
);

