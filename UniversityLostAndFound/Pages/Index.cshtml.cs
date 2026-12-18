using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;
using UniversityLostAndFound.Services;

namespace UniversityLostAndFound.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly ArchiveService _archiveService;

    public IndexModel(AppDbContext db, ArchiveService archiveService)
    {
        _db = db;
        _archiveService = archiveService;
    }

    [BindProperty(SupportsGet = true)]
    public ItemType? TypeFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? CategoryFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? LocationFilter { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? SearchQuery { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Tab { get; set; }

    public int TotalActiveCount { get; private set; }
    public int TotalActiveLostCount { get; private set; }
    public int TotalActiveFoundCount { get; private set; }
    public int TotalReturnedArchivedCount { get; private set; }

    public List<Item> ActiveItems { get; private set; } = [];
    public List<Item> HandedOverItems { get; private set; } = [];

    public bool HasFilters =>
        TypeFilter.HasValue
        || !string.IsNullOrWhiteSpace(CategoryFilter)
        || !string.IsNullOrWhiteSpace(LocationFilter)
        || !string.IsNullOrWhiteSpace(SearchQuery);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        // Quick consistency check to auto-archive expired 24h handover items immediately
        await _archiveService.ArchiveExpiredItemsAsync(cancellationToken);

        // Summary statistics
        TotalActiveCount = await _db.Items.CountAsync(i => i.Status == ItemStatus.Active, cancellationToken);
        TotalActiveLostCount = await _db.Items.CountAsync(
            i => i.Status == ItemStatus.Active && i.Type == ItemType.Lost,
            cancellationToken);
        TotalActiveFoundCount = await _db.Items.CountAsync(
            i => i.Status == ItemStatus.Active && i.Type == ItemType.Found,
            cancellationToken);
        TotalReturnedArchivedCount = await _db.Items.CountAsync(
            i => i.Status == ItemStatus.HandedOver || i.Status == ItemStatus.Archived,
            cancellationToken);

        // Query active items with filters
        var activeQuery = _db.Items
            .AsNoTracking()
            .Where(i => i.Status == ItemStatus.Active);

        if (TypeFilter.HasValue)
        {
            activeQuery = activeQuery.Where(i => i.Type == TypeFilter.Value);
        }

        if (!string.IsNullOrWhiteSpace(CategoryFilter))
        {
            activeQuery = activeQuery.Where(i => i.CategoryKey == CategoryFilter);
        }

        if (!string.IsNullOrWhiteSpace(LocationFilter))
        {
            activeQuery = activeQuery.Where(i => i.LocationKey == LocationFilter);
        }

        var activeList = await activeQuery
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var term = SearchQuery.Trim();
            activeList = activeList
                .Where(i => i.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || (i.Description != null && i.Description.Contains(term, StringComparison.OrdinalIgnoreCase))
                            || i.ContactInfo.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        ActiveItems = activeList;

        // Query recently handed over items (24h grace period)
        HandedOverItems = await _db.Items
            .AsNoTracking()
            .Where(i => i.Status == ItemStatus.HandedOver)
            .OrderByDescending(i => i.HandedOverAt)
            .ToListAsync(cancellationToken);
    }

    public static double GetRemainingHours(Item item)
    {
        if (item.HandedOverAt is null)
        {
            return 0;
        }

        var elapsed = DateTime.UtcNow - item.HandedOverAt.Value;
        return Math.Max(0, 24.0 - elapsed.TotalHours);
    }
}
