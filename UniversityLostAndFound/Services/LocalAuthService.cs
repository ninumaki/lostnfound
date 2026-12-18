using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;

namespace UniversityLostAndFound.Services;

public partial class LocalAuthService
{
    private static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);
    private readonly AppDbContext _db;
    private readonly ILogger<LocalAuthService> _logger;

    public LocalAuthService(AppDbContext db, ILogger<LocalAuthService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Validates and normalizes an email address or phone number.
    /// Returns null if the input is neither a valid email nor a valid phone number.
    /// </summary>
    public static string? NormalizeContact(string? rawContact)
    {
        if (string.IsNullOrWhiteSpace(rawContact))
        {
            return null;
        }

        var trimmed = rawContact.Trim();
        if (trimmed.Contains('@'))
        {
            return EmailRegex().IsMatch(trimmed) ? trimmed.ToLowerInvariant() : null;
        }

        var digitsOnly = NonDigitRegex().Replace(trimmed, string.Empty);
        if (digitsOnly.Length < 7 || digitsOnly.Length > 15)
        {
            return null;
        }

        return trimmed.StartsWith('+') ? "+" + digitsOnly : "+" + digitsOnly;
    }

    public async Task<StudentUser?> FindUserByContactAsync(string normalizedContact, CancellationToken ct = default)
    {
        return await _db.StudentUsers
            .FirstOrDefaultAsync(u => u.Contact == normalizedContact, ct);
    }

    public async Task<StudentUser?> FindUserByIdAsync(int userId, CancellationToken ct = default)
    {
        return await _db.StudentUsers
            .FirstOrDefaultAsync(u => u.Id == userId, ct);
    }

    /// <summary>
    /// Generates a 6-digit one-time verification code stored in SQLite (valid for 5 minutes)
    /// and logs it locally for test-mode authentication without external SMS/SMTP gateways.
    /// </summary>
    public async Task<string> GenerateCodeAsync(string normalizedContact, CancellationToken ct = default)
    {
        var previousCodes = await _db.AuthCodes
            .Where(c => c.Contact == normalizedContact && !c.IsUsed)
            .ToListAsync(ct);

        foreach (var prev in previousCodes)
        {
            prev.IsUsed = true;
        }

        var code = Random.Shared.Next(100000, 1000000).ToString();
        var authCode = new AuthCode
        {
            Contact = normalizedContact,
            Code = code,
            ExpiresAt = DateTime.UtcNow.Add(CodeLifetime),
            IsUsed = false,
            CreatedAt = DateTime.UtcNow
        };

        _db.AuthCodes.Add(authCode);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("[LOCAL TEST AUTH] Verification code for {Contact}: {Code}", normalizedContact, code);
        return code;
    }

    public async Task<bool> VerifyAndConsumeCodeAsync(string normalizedContact, string? code, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var cleanCode = code.Trim();
        var now = DateTime.UtcNow;

        var record = await _db.AuthCodes
            .Where(c => c.Contact == normalizedContact
                        && c.Code == cleanCode
                        && !c.IsUsed
                        && c.ExpiresAt >= now)
            .OrderByDescending(c => c.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (record is null)
        {
            return false;
        }

        record.IsUsed = true;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<StudentUser> CreateUserAsync(
        string normalizedContact,
        string fullName,
        string buildingKey,
        string studyGroup,
        string? institute = null,
        string? phoneNumber = null,
        CancellationToken ct = default)
    {
        var resolvedPhone = !string.IsNullOrWhiteSpace(phoneNumber)
            ? phoneNumber.Trim()
            : (!normalizedContact.Contains('@') ? normalizedContact : null);

        var user = new StudentUser
        {
            Contact = normalizedContact,
            PhoneNumber = resolvedPhone,
            FullName = fullName.Trim(),
            BuildingKey = buildingKey,
            Institute = string.IsNullOrWhiteSpace(institute) ? null : institute.Trim(),
            StudyGroup = studyGroup.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        _db.StudentUsers.Add(user);
        await _db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<StudentUser?> UpdateProfileAsync(
        int userId,
        string fullName,
        string buildingKey,
        string studyGroup,
        string? institute = null,
        string? phoneNumber = null,
        CancellationToken ct = default)
    {
        var user = await _db.StudentUsers.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return null;
        }

        user.FullName = fullName.Trim();
        user.PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        user.BuildingKey = buildingKey;
        user.Institute = string.IsNullOrWhiteSpace(institute) ? null : institute.Trim();
        user.StudyGroup = studyGroup.Trim();
        await _db.SaveChangesAsync(ct);
        return user;
    }

    public static ClaimsPrincipal BuildPrincipal(StudentUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new("contact", user.Contact),
            new("phone", user.PhoneNumber ?? string.Empty),
            new("building", user.BuildingKey),
            new("institute", user.Institute ?? string.Empty),
            new("group", user.StudyGroup)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return new ClaimsPrincipal(identity);
    }

    public static int? GetCurrentUserId(ClaimsPrincipal? principal)
    {
        var raw = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : null;
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"\D+", RegexOptions.Compiled)]
    private static partial Regex NonDigitRegex();
}
