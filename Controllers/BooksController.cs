using BookSite.Web.Models;
using BookSite.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace BookSite.Web.Controllers;

public class BooksController : Controller
{
    private readonly GoogleBooksService _svc;
    public BooksController(GoogleBooksService svc) => _svc = svc;


    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] string? q, [FromQuery] string[]? genres, [FromQuery] string? lang, [FromQuery] int page = 1, CancellationToken ct = default)
    {

        var selected = genres?.ToList() ?? new List<string>();

        // İlk yükte boş olursa örnek arama kullan (UI geri bildirim verir)
        if (string.IsNullOrWhiteSpace(q) && selected.Count == 0)
            q = " ";

        var selectedLanguage = lang ?? "tr";
        ViewBag.SelectedLanguage = selectedLanguage;
        var req = new BookSearchRequest(q, selected, page, 20, selectedLanguage);

        var result = await _svc.SearchAsync(req, ct);

        ViewBag.Query = q;
        ViewBag.SelectedGenres = selected.ToArray();
        return View(result);
    }

    [HttpGet("/books/{id}")]
    public async Task<IActionResult> Detail(string id, CancellationToken ct)
    {
        var book = await _svc.GetByIdAsync(id, ct);
        return book is null ? NotFound() : View(book);
    }
}
