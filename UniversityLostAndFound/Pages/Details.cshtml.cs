using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;
using UniversityLostAndFound.Services;

namespace UniversityLostAndFound.Pages;

public class DetailsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly ArchiveService _archiveService;

    public DetailsModel(AppDbContext db, ArchiveService archiveService)
    {
        _db = db;
        _archiveService = archiveService;
    }

    public Item Item { get; private set; } = null!;
    public List<Item> MatchedItems { get; private set; } = [];
    public bool CreatedSuccess { get; private set; }
    public bool StatusUpdated { get; private set; }
    public bool CanManageStatus { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id, CancellationToken cancellationToken)
    {
        await _archiveService.ArchiveExpiredItemsAsync(cancellationToken);

        var item = await _db.Items
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (item is null)
        {
            return NotFound();
        }

        Item = item;
        CanManageStatus = IsItemOwner(item);
        CreatedSuccess = TempData["CreatedSuccess"] is true;
        StatusUpdated = TempData["StatusUpdated"] is true;

        if (TempData["MatchedItemIds"] is string rawIds && !string.IsNullOrWhiteSpace(rawIds))
        {
            var ids = rawIds
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s, out var parsed) ? parsed : -1)
                .Where(x => x > 0)
                .ToList();

            if (ids.Count > 0)
            {
                var foundMatches = await _db.Items
                    .AsNoTracking()
                    .Where(i => ids.Contains(i.Id))
                    .ToListAsync(cancellationToken);

                // Preserve relevance order returned by MatchService
                var lookup = foundMatches.ToDictionary(i => i.Id);
                MatchedItems = ids
                    .Where(lookup.ContainsKey)
                    .Select(x => lookup[x])
                    .ToList();
            }
        }

        return Page();
    }

    public async Task<IActionResult> OnPostMarkHandedOverAsync(int id, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }

        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        if (!IsItemOwner(item))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (item.Status == ItemStatus.Active)
        {
            item.Status = ItemStatus.HandedOver;
            item.HandedOverAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            TempData["StatusUpdated"] = true;
        }

        return RedirectToPage("/Details", new { id });
    }

    public async Task<IActionResult> OnPostUndoHandoverAsync(int id, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }

        var item = await _db.Items.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (item is null)
        {
            return NotFound();
        }

        if (!IsItemOwner(item))
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        if (item.Status == ItemStatus.HandedOver)
        {
            item.Status = ItemStatus.Active;
            item.HandedOverAt = null;
            await _db.SaveChangesAsync(cancellationToken);
            TempData["StatusUpdated"] = true;
        }

        return RedirectToPage("/Details", new { id });
    }

    private bool IsItemOwner(Item item)
    {
        var currentUserId = LocalAuthService.GetCurrentUserId(User);
        return currentUserId.HasValue && item.UserId.HasValue && item.UserId.Value == currentUserId.Value;
    }
}
