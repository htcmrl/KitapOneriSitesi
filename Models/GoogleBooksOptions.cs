namespace BookSite.Web.Models;

public sealed class GoogleBooksOptions
{
    public string BaseUrl { get; set; } = "https://www.googleapis.com/books/v1/";
    public string? ApiKey { get; set; }
    public int DefaultMaxResults { get; set; } = 20;

}