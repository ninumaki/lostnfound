using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;
using UniversityLostAndFound.Services;

namespace UniversityLostAndFound.Pages;

[Authorize]
public class CreateModel : PageModel
{
    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5 MB

    private readonly AppDbContext _db;
    private readonly MatchService _matchService;
    private readonly IWebHostEnvironment _env;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public CreateModel(
        AppDbContext db,
        MatchService matchService,
        IWebHostEnvironment env,
        IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _matchService = matchService;
        _env = env;
        _localizer = localizer;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public class InputModel
    {
        [Required]
        public ItemType Type { get; set; } = ItemType.Lost;

        [Required]
        [StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        [Required]
        public string CategoryKey { get; set; } = ItemCatalog.Categories[0];

        [Required]
        public string LocationKey { get; set; } = ItemCatalog.Locations[0];

        [StringLength(150)]
        public string? SecretQuestion { get; set; }

        [Required]
        [StringLength(100)]
        public string ContactInfo { get; set; } = string.Empty;

        public IFormFile? Photo { get; set; }
    }

    public void OnGet()
    {
        if (User.Identity?.IsAuthenticated == true && string.IsNullOrWhiteSpace(Input.ContactInfo))
        {
            var phone = User.FindFirstValue("phone");
            Input.ContactInfo = !string.IsNullOrWhiteSpace(phone)
                ? phone
                : (User.FindFirstValue("contact") ?? string.Empty);
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ItemCatalog.Categories.Contains(Input.CategoryKey))
        {
            ModelState.AddModelError(nameof(Input) + "." + nameof(Input.CategoryKey), _localizer["Err_InvalidCategory"]);
        }

        if (!ItemCatalog.Locations.Contains(Input.LocationKey))
        {
            ModelState.AddModelError(nameof(Input) + "." + nameof(Input.LocationKey), _localizer["Err_InvalidLocation"]);
        }

        string? savedImagePath = null;
        if (Input.Photo is not null && Input.Photo.Length > 0)
        {
            var ext = Path.GetExtension(Input.Photo.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
            {
                ModelState.AddModelError(nameof(Input) + "." + nameof(Input.Photo), _localizer["Err_InvalidImageType"]);
            }
            else if (Input.Photo.Length > MaxFileSizeBytes)
            {
                ModelState.AddModelError(nameof(Input) + "." + nameof(Input.Photo), _localizer["Err_ImageTooLarge"]);
            }
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (Input.Photo is not null && Input.Photo.Length > 0)
        {
            var ext = Path.GetExtension(Input.Photo.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid():N}{ext}";
            var contentRoot = !string.IsNullOrWhiteSpace(_env.ContentRootPath)
                ? _env.ContentRootPath
                : AppContext.BaseDirectory;
            var webRootPath = !string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? _env.WebRootPath
                : Path.Combine(contentRoot, "wwwroot");
            var imagesDir = Path.Combine(webRootPath, "images");
            Directory.CreateDirectory(imagesDir);
            var fullPath = Path.Combine(imagesDir, fileName);

            await using var stream = System.IO.File.Create(fullPath);
            await Input.Photo.CopyToAsync(stream, cancellationToken);
            savedImagePath = $"/images/{fileName}";
        }

        var currentUserId = LocalAuthService.GetCurrentUserId(User);
        var item = new Item
        {
            Type = Input.Type,
            Status = ItemStatus.Active,
            Title = Input.Title.Trim(),
            Description = string.IsNullOrWhiteSpace(Input.Description) ? null : Input.Description.Trim(),
            CategoryKey = Input.CategoryKey,
            LocationKey = Input.LocationKey,
            SecretQuestion = string.IsNullOrWhiteSpace(Input.SecretQuestion) ? null : Input.SecretQuestion.Trim(),
            ContactInfo = Input.ContactInfo.Trim(),
            ImagePath = savedImagePath,
            CreatedAt = DateTime.UtcNow,
            UserId = currentUserId,
            AuthorName = currentUserId.HasValue ? User.Identity?.Name : null,
            AuthorGroup = currentUserId.HasValue ? User.FindFirstValue("group") : null
        };

        _db.Items.Add(item);
        await _db.SaveChangesAsync(cancellationToken);

        // Find smart matches against opposite active items in the same category (last 14 days)
        var matches = await _matchService.FindMatchesAsync(item, cancellationToken);
        TempData["CreatedSuccess"] = true;
        if (matches.Count > 0)
        {
            TempData["MatchedItemIds"] = string.Join(",", matches.Select(m => m.Id));
        }

        return RedirectToPage("/Details", new { id = item.Id });
    }
}
