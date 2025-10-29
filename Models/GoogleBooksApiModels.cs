namespace BookSite.Web.Models;

public sealed class GoogleVolumesResponse
{
    public int TotalItems { get; set; }
    public List<GoogleVolume>? Items { get; set; }
}

public sealed class GoogleVolume
{
    public string? Id { get; set; }
    public GoogleVolumeInfo? VolumeInfo { get; set; }
}

public sealed class GoogleVolumeInfo
{
    public string? Title { get; set; }
    public List<string>? Authors { get; set; }
    public string? Description { get; set; }
    public string? PublishedDate { get; set; }
    public List<string>? Categories { get; set; }
    public float? AverageRating { get; set; }
    public GoogleImageLinks? ImageLinks { get; set; }
    public string? Language { get; set; }
}

public sealed class GoogleImageLinks
{
    public string? Thumbnail { get; set; }
}