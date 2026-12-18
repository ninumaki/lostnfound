using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;
using UniversityLostAndFound.Services;

namespace UniversityLostAndFound.Pages;

public class AuthModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly LocalAuthService _authService;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AuthModel(
        AppDbContext db,
        LocalAuthService authService,
        IStringLocalizer<SharedResource> localizer)
    {
        _db = db;
        _authService = authService;
        _localizer = localizer;
    }

    [BindProperty(SupportsGet = true)]
    public string Mode { get; set; } = "login"; // "login" or "register"

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    [BindProperty]
    public string Step { get; set; } = "contact"; // "contact" or "verify"

    [BindProperty]
    public bool NeedsProfileDetails { get; set; }

    [BindProperty]
    [StringLength(120)]
    public string? Contact { get; set; }

    [BindProperty]
    [StringLength(30)]
    public string? PhoneNumber { get; set; }

    [BindProperty]
    [StringLength(120)]
    public string? FullName { get; set; }

    [BindProperty]
    [StringLength(50)]
    public string BuildingKey { get; set; } = ItemCatalog.StudyBuildings[0];

    [BindProperty]
    [StringLength(120)]
    public string? Institute { get; set; }

    [BindProperty]
    [StringLength(40)]
    public string? StudyGroup { get; set; }

    [BindProperty]
    [StringLength(10)]
    public string? VerificationCode { get; set; }

    /// <summary>
    /// Shown directly in UI for local test mode instead of sending a real SMS/Email.
    /// </summary>
    [BindProperty]
    public string? DemoGeneratedCode { get; set; }

    public StudentUser? CurrentUser { get; private set; }
    public List<Item> MyItems { get; private set; } = [];
    public bool ProfileSaved { get; private set; }
    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadSignedInUserAsync(cancellationToken);
        ProfileSaved = TempData["ProfileSaved"] is true;
        return Page();
    }

    public async Task<IActionResult> OnPostSendCodeAsync(CancellationToken cancellationToken)
    {
        var normalized = LocalAuthService.NormalizeContact(Contact);
        if (normalized is null)
        {
            ErrorMessage = _localizer["Auth_ErrInvalidContact"];
            Step = "contact";
            return Page();
        }

        var existingUser = await _authService.FindUserByContactAsync(normalized, cancellationToken);

        if (string.Equals(Mode, "register", StringComparison.OrdinalIgnoreCase))
        {
            if (existingUser is not null)
            {
                ErrorMessage = _localizer["Auth_ErrAlreadyRegistered"];
                Mode = "login";
                Step = "contact";
                Contact = normalized;
                return Page();
            }

            if (string.IsNullOrWhiteSpace(FullName)
                || string.IsNullOrWhiteSpace(StudyGroup)
                || !ItemCatalog.StudyBuildings.Contains(BuildingKey))
            {
                ErrorMessage = _localizer["Auth_ErrProfileRequired"];
                Step = "contact";
                return Page();
            }
        }

        Contact = normalized;
        NeedsProfileDetails = existingUser is null;
        DemoGeneratedCode = await _authService.GenerateCodeAsync(normalized, cancellationToken);
        Step = "verify";

        return Page();
    }

    public async Task<IActionResult> OnPostResendCodeAsync(CancellationToken cancellationToken)
    {
        var normalized = LocalAuthService.NormalizeContact(Contact);
        if (normalized is null)
        {
            ErrorMessage = _localizer["Auth_ErrInvalidContact"];
            Step = "contact";
            return Page();
        }

        var existingUser = await _authService.FindUserByContactAsync(normalized, cancellationToken);
        Contact = normalized;
        NeedsProfileDetails = existingUser is null;
        DemoGeneratedCode = await _authService.GenerateCodeAsync(normalized, cancellationToken);
        Step = "verify";
        VerificationCode = string.Empty;

        return Page();
    }

    public async Task<IActionResult> OnPostVerifyCodeAsync(CancellationToken cancellationToken)
    {
        var normalized = LocalAuthService.NormalizeContact(Contact);
        if (normalized is null)
        {
            ErrorMessage = _localizer["Auth_ErrInvalidContact"];
            Step = "contact";
            return Page();
        }

        Contact = normalized;
        var existingUser = await _authService.FindUserByContactAsync(normalized, cancellationToken);
        NeedsProfileDetails = existingUser is null;

        if (existingUser is null)
        {
            if (string.IsNullOrWhiteSpace(FullName)
                || string.IsNullOrWhiteSpace(StudyGroup)
                || !ItemCatalog.StudyBuildings.Contains(BuildingKey))
            {
                ErrorMessage = _localizer["Auth_ErrProfileRequired"];
                Step = "verify";
                return Page();
            }
        }

        var valid = await _authService.VerifyAndConsumeCodeAsync(normalized, VerificationCode, cancellationToken);
        if (!valid)
        {
            ErrorMessage = _localizer["Auth_ErrInvalidCode"];
            Step = "verify";
            return Page();
        }

        var user = existingUser ?? await _authService.CreateUserAsync(
            normalized,
            FullName!,
            BuildingKey,
            StudyGroup!,
            Institute,
            PhoneNumber,
            cancellationToken);

        await SignInUserAsync(user);

        if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
        {
            return LocalRedirect(ReturnUrl);
        }

        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostUpdateProfileAsync(CancellationToken cancellationToken)
    {
        var userId = LocalAuthService.GetCurrentUserId(User);
        if (userId is null)
        {
            return RedirectToPage("/Auth");
        }

        if (string.IsNullOrWhiteSpace(FullName)
            || string.IsNullOrWhiteSpace(StudyGroup)
            || !ItemCatalog.StudyBuildings.Contains(BuildingKey))
        {
            ErrorMessage = _localizer["Auth_ErrProfileRequired"];
            await LoadSignedInUserAsync(cancellationToken);
            return Page();
        }

        var updated = await _authService.UpdateProfileAsync(
            userId.Value,
            FullName,
            BuildingKey,
            StudyGroup,
            Institute,
            PhoneNumber,
            cancellationToken);

        if (updated is not null)
        {
            await SignInUserAsync(updated);
            TempData["ProfileSaved"] = true;
        }

        if (!string.IsNullOrWhiteSpace(ReturnUrl) && Url.IsLocalUrl(ReturnUrl))
        {
            return LocalRedirect(ReturnUrl);
        }

        return RedirectToPage("/Auth");
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToPage("/Index");
    }

    private async Task SignInUserAsync(StudentUser user)
    {
        var principal = LocalAuthService.BuildPrincipal(user);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(14)
            });
    }

    private async Task LoadSignedInUserAsync(CancellationToken cancellationToken)
    {
        var userId = LocalAuthService.GetCurrentUserId(User);
        if (userId is null)
        {
            return;
        }

        CurrentUser = await _authService.FindUserByIdAsync(userId.Value, cancellationToken);
        if (CurrentUser is null)
        {
            return;
        }

        FullName = CurrentUser.FullName;
        Contact = CurrentUser.Contact;
        PhoneNumber = CurrentUser.PhoneNumber;
        BuildingKey = ItemCatalog.StudyBuildings.Contains(CurrentUser.BuildingKey)
            ? CurrentUser.BuildingKey
            : ItemCatalog.StudyBuildings[0];
        Institute = CurrentUser.Institute;
        StudyGroup = CurrentUser.StudyGroup;

        MyItems = await _db.Items
            .AsNoTracking()
            .Where(i => i.UserId == CurrentUser.Id)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public static string GetInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return "ST";
        }

        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2)
        {
            return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[1][0])}";
        }

        return parts[0].Length >= 2
            ? parts[0][..2].ToUpperInvariant()
            : parts[0].ToUpperInvariant();
    }
}
