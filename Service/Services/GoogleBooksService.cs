using System.Net.Http.Headers;
using System.Net.Http.Json;
using BookSite.Web.Models;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace BookSite.Web.Services;

public sealed class GoogleBooksService
{
    private readonly HttpClient _http;
    private readonly GoogleBooksOptions _opt;
    private readonly ILogger<GoogleBooksService> _logger;

    private static readonly Dictionary<string, string> _genreMap = new()
    {
        { "Anı", "Biography & Autobiography" },
        { "Bilim", "Science" },
        { "Biyografi", "Biography & Autobiography" },
        { "Deneme", "Essay" },
        { "Eğitim", "Education" },
        { "Felsefe", "Philosophy" },
        { "Tarih", "History" },
        { "Gezi", "Travel" },
        { "Hikaye", "Short Stories" },
        { "İş", "Business" },
        { "Ekonomi", "Economics" },
        { "Hukuk", "Law" },
        { "Mektup", "Letters" },
        { "Mizah", "Humor" },
        { "Polisiye", "Mystery" },
        { "Psikoloji", "Psychology" },
        { "Roman", "Fiction" },
        { "Sağlık", "Health & Fitness" },
        { "Teknoloji", "Technology" },
        { "Müzik", "Music" },
        { "Şiir", "Poetry" }
    };

    public GoogleBooksService(
    HttpClient http,
    IOptions<GoogleBooksOptions> opt,
    ILogger<GoogleBooksService> logger)
    {
        _http = http;
        _opt = opt.Value;
        _logger = logger;

        // Güvenli default header'lar
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("BookSite", "1.0"));

        if (!_http.DefaultRequestHeaders.Accept.Any(h => h.MediaType == "application/json"))
            _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    // PUBLIC API 

    public async Task<PagedResult<BookDto>> SearchAsync(BookSearchRequest r, CancellationToken ct = default)
    {
        var pageSize = Math.Clamp(r.PageSize, 1, 40);
        var startIndex = Math.Max(0, (r.Page - 1) * pageSize);

        // q parametresi: boşsa güvenli varsayılan atayalım
        var terms = new List<string>();
        // Arama kutusundan gelen metni ekle
        if (!string.IsNullOrWhiteSpace(r.Text)) terms.Add(r.Text.Trim());

        if (r.Genres is { Count: > 0 })
        {
            // Eğer seçilen dil İngilizce ise, sözlüğü kullanarak İngilizce terimlerle arama yap.
            if (r.Language == "en")
            {
                foreach (var turkishGenre in r.Genres)
                {
                    if (_genreMap.TryGetValue(turkishGenre, out var englishApiTerm))
                    {
                        terms.Add($"\"{englishApiTerm}\""); // Örn: "Biography & Autobiography"
                    }
                }
            }
            else // Diğer tüm durumlar için doğrudan Türkçe terimleri kullan.
            {
                terms.AddRange(r.Genres); // Örn: "Biyografi"
            }
        }


        // Arama terimlerini birleştir. Eğer hiç terim yoksa "türkiye" gibi genel bir arama yap
        var q = terms.Count == 0 ? "türkiye" : string.Join(" ", terms);

        var query = new Dictionary<string, string?>
        {
            ["q"] = q,
            ["startIndex"] = startIndex.ToString(),
            ["maxResults"] = "40"
        };
        if (!string.IsNullOrWhiteSpace(_opt.ApiKey))
            query["key"] = _opt.ApiKey;


        var url = BuildAbsoluteUrl("volumes", query);

        _logger.LogInformation("GoogleBooks SEARCH {Url}", RedactKey(url));

        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);

        await EnsureSuccessWithBody(resp, "Search");


        var data = await resp.Content.ReadFromJsonAsync<GoogleVolumesResponse>(cancellationToken: ct)
                   ?? new GoogleVolumesResponse { TotalItems = 0, Items = new() };

        var apiItems = data.Items ?? new();

        // Bu filtre, API ne gönderirse göndersin, sadece dili "tr" olanları seçecek.
        if (!string.IsNullOrWhiteSpace(r.Language))
        {
            apiItems = apiItems
                .Where(item => item.VolumeInfo?.Language == r.Language)
                .ToList();
        }

        var items = apiItems // Artık doğru dildeki listeyi kullanıyoruz
            .Select(Map)
            .Where(x => x is not null)!
            .Cast<BookDto>()
            .ToList();

        // Filtrelenmiş listenin sadece ilk 'pageSize' (yani 20) kadarını al.
        var itemsForPage = items.Take(pageSize).ToList();
        // Sonucu, KIRPILMIŞ liste ile oluşturup gönder.
        return new PagedResult<BookDto>(itemsForPage, data.TotalItems, r.Page, pageSize);
    }

    public async Task<BookDto?> GetByIdAsync(string id, CancellationToken ct = default)
    {
        var query = new Dictionary<string, string?>();
        if (!string.IsNullOrWhiteSpace(_opt.ApiKey))
            query["key"] = _opt.ApiKey;

        var url = BuildAbsoluteUrl($"volumes/{id}", query);

        _logger.LogInformation("GoogleBooks GET BY ID {Url}", RedactKey(url));

        using var resp = await _http.GetAsync(url, ct);
        await EnsureSuccessWithBody(resp, "GetById");

        var v = await resp.Content.ReadFromJsonAsync<GoogleVolume>(cancellationToken: ct);
        return v is null ? null : Map(v);
    }

    // Sağlık kontrolü: sabit bir arama döndürür (bağlantıyı test etmek için)
    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        try
        {
            var res = await SearchAsync(new BookSearchRequest("asimov", null, 1, 3), ct);
            return res.Items.Count > 0;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Ping failed");
            return false;
        }
    }

    // HELPERS

    private Uri BuildAbsoluteUrl(string relativePath, IDictionary<string, string?> query)
    {
        // BaseUrl zorunlu, sonunda / olsa da olmasa da güvenli birleştirme
        var baseUrl = _opt.BaseUrl?.Trim();
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("GoogleBooksOptions.BaseUrl yapılandırılmamış.");

        if (!baseUrl.EndsWith("/")) baseUrl += "/";

        var full = QueryHelpers.AddQueryString(relativePath, query);
        // Mutlak URL üret
        if (Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri) &&
            Uri.TryCreate(baseUri, full, out var absolute))
        {
            return absolute;
        }

        // Fallback (çok düşük ihtimal)
        return new Uri($"{baseUrl}{full}");
    }

    private async Task EnsureSuccessWithBody(HttpResponseMessage resp, string opName)
    {
        if (resp.IsSuccessStatusCode) return;

        var body = string.Empty;
        try { body = await resp.Content.ReadAsStringAsync(); } catch { /* yut */ }

        var msg = $"Google Books {opName} failed: {(int)resp.StatusCode} {resp.ReasonPhrase}. Body: {Truncate(body, 500)}";
        _logger.LogError("{Msg}", msg);
        throw new HttpRequestException(msg);
    }

    private static string RedactKey(Uri url)
    {
        var q = QueryHelpers.ParseQuery(url.Query);
        if (q.TryGetValue("key", out var key) && key.Count > 0)
        {
            // listenin İÇİNDEKİ ilk elemanın null veya boş olup olmadığının kontrolü
            var firstKeyValue = key[0];
            if (!string.IsNullOrEmpty(firstKeyValue))
            {
                // Artık 'firstKeyValue' değişkeninin null olmadığından eminiz
                var redacted = url.ToString().Replace(firstKeyValue, "**REDACTED**");
                return redacted;
            }
        }

        // Eğer anahtar bulunamazsa, liste boşsa veya listenin ilk elemanı null/boş ise orijinal URL'i güvenli bir şekilde döndür.
        return url.ToString();
    }

    private static string Truncate(string? s, int max)
        => string.IsNullOrEmpty(s) ? string.Empty : (s.Length <= max ? s : s.Substring(0, max) + "…");

    private static BookDto? Map(GoogleVolume v)
    {
        var info = v.VolumeInfo;
        if (v.Id is null || info is null) return null;

        int? year = null;
        if (!string.IsNullOrWhiteSpace(info.PublishedDate) && info.PublishedDate.Length >= 4)
        {
            int.TryParse(info.PublishedDate.Substring(0, 4), out var y);
            year = y;
        }

        return new BookDto(
            v.Id,
            info.Title ?? "(Untitled)",
            info.Authors?.FirstOrDefault(),
            info.Description,
            year,
            info.Categories?.ToList() ?? new List<string>(),
            info.AverageRating,
            info.ImageLinks?.Thumbnail
        );
    }
}