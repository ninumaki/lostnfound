using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;

namespace UniversityLostAndFound.Services;

public class ArchiveService
{
    private readonly AppDbContext _db;
    private readonly ILogger<ArchiveService> _logger;

    public ArchiveService(AppDbContext db, ILogger<ArchiveService> logger)
    {
        _db = db;
        _logger = logger;
    }

    /// <summary>
    /// Transitions HandedOver items whose 24-hour grace period has elapsed to Archived.
    /// </summary>
    public async Task<int> ArchiveExpiredItemsAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow.AddHours(-24);

        var expiredItems = await _db.Items
            .Where(i => i.Status == ItemStatus.HandedOver
                        && i.HandedOverAt != null
                        && i.HandedOverAt <= cutoff)
            .ToListAsync(cancellationToken);

        if (expiredItems.Count == 0)
        {
            return 0;
        }

        foreach (var item in expiredItems)
        {
            item.Status = ItemStatus.Archived;
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Archived {Count} expired handed-over item(s).", expiredItems.Count);
        return expiredItems.Count;
    }
}
