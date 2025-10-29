using BookSite.Web.Models;
using BookSite.Web.Services;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<GoogleBooksOptions>(builder.Configuration.GetSection("GoogleBooks"));


builder.Services.AddHttpClient<GoogleBooksService>((sp, http) =>
{
    var opt = sp.GetRequiredService<IOptions<GoogleBooksOptions>>().Value;
    http.BaseAddress = new Uri(opt.BaseUrl);
    http.Timeout = TimeSpan.FromSeconds(10);
});

builder.Services.AddControllersWithViews();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Books}/{action=Index}/{id?}");

app.Run();