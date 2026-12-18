using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.WebEncoders;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Services;

var builder = WebApplication.CreateBuilder(args);

// Render Basic Latin + Cyrillic (Russian/Kazakh) cleanly as UTF-8 in HTML
builder.Services.Configure<WebEncoderOptions>(options =>
{
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.BasicLatin, UnicodeRanges.Cyrillic);
});

var contentRootPath = !string.IsNullOrWhiteSpace(builder.Environment.ContentRootPath)
    ? builder.Environment.ContentRootPath
    : AppContext.BaseDirectory;

// Store DataProtection keys locally so antiforgery tokens work reliably across environments
var keysDir = Path.Combine(contentRootPath, "App_Data", "DataProtection-Keys");
Directory.CreateDirectory(keysDir);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(keysDir));

// Database (SQLite)
var dbPath = Path.Combine(contentRootPath, "lostandfound.db");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite($"Data Source={dbPath}"));

// Localization (kk, ru [default], en)
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");

var supportedCultures = new[]
{
    new CultureInfo("ru"),
    new CultureInfo("kk"),
    new CultureInfo("en")
};

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("ru");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

// Application services
builder.Services.AddScoped<ArchiveService>();
builder.Services.AddScoped<MatchService>();
builder.Services.AddScoped<LocalAuthService>();
builder.Services.AddHostedService<ArchiveBackgroundService>();

// Local Cookie Authentication (code-based sign-in)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth";
        options.LogoutPath = "/Auth";
        options.ExpireTimeSpan = TimeSpan.FromDays(14);
        options.SlidingExpiration = true;
    });

builder.Services.AddRazorPages()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization();

var app = builder.Build();

// Ensure SQLite database is created, upgraded, and seeded on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    DbInitializer.EnsureSchemaUpToDate(db);
    DbInitializer.Seed(db);
}

// Resolve web root reliably (supports dotnet run, Visual Studio, and direct .exe launch from bin/)
var candidateRoots = new[]
{
    app.Environment.WebRootPath,
    Path.Combine(contentRootPath, "wwwroot"),
    Path.Combine(AppContext.BaseDirectory, "wwwroot")
};

var webRootPath = candidateRoots
    .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p) && File.Exists(Path.Combine(p, "css", "site.css")))
    ?? candidateRoots.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p))
    ?? Path.Combine(AppContext.BaseDirectory, "wwwroot");

Directory.CreateDirectory(webRootPath);
app.Environment.WebRootPath = webRootPath;
app.Environment.WebRootFileProvider = new PhysicalFileProvider(webRootPath);

var imagesDir = Path.Combine(webRootPath, "images");
Directory.CreateDirectory(imagesDir);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(webRootPath)
});
app.UseRequestLocalization();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Language switcher endpoint
app.MapGet("/set-language", (HttpContext httpContext, string? culture, string? returnUrl) =>
{
    var allowedCultures = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "kk", "ru", "en" };
    var selectedCulture = !string.IsNullOrWhiteSpace(culture) && allowedCultures.Contains(culture)
        ? culture.ToLowerInvariant()
        : "ru";

    httpContext.Response.Cookies.Append(
        CookieRequestCultureProvider.DefaultCookieName,
        CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(selectedCulture)),
        new CookieOptions
        {
            Expires = DateTimeOffset.UtcNow.AddYears(1),
            IsEssential = true,
            HttpOnly = false,
            SameSite = SameSiteMode.Lax
        });

    var safeReturnUrl = !string.IsNullOrWhiteSpace(returnUrl)
                        && returnUrl.StartsWith('/')
                        && !returnUrl.StartsWith("//")
                        && !returnUrl.StartsWith("/\\")
        ? returnUrl
        : "/";

    return Results.LocalRedirect(safeReturnUrl);
});

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
