using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using UniversityLostAndFound.Data;
using UniversityLostAndFound.Models;

namespace UniversityLostAndFound.Services;

public partial class MatchService
{
    private readonly AppDbContext _db;

    public MatchService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<Item>> FindMatchesAsync(Item newItem, CancellationToken cancellationToken = default)
    {
        var queryTokens = TokenizeAndStem(newItem.Title);
        if (queryTokens.Count == 0)
        {
            return [];
        }

        var oppositeType = newItem.Type == ItemType.Lost ? ItemType.Found : ItemType.Lost;
        var cutoffDate = DateTime.UtcNow.AddDays(-14);

        var candidates = await _db.Items
            .AsNoTracking()
            .Where(i => i.Id != newItem.Id
                        && i.Status == ItemStatus.Active
                        && i.Type == oppositeType
                        && i.CategoryKey == newItem.CategoryKey
                        && i.CreatedAt >= cutoffDate)
            .ToListAsync(cancellationToken);

        var scored = new List<(Item Item, int Score)>();

        foreach (var candidate in candidates)
        {
            var titleTokens = TokenizeAndStem(candidate.Title);
            var descTokens = TokenizeAndStem(candidate.Description);

            int score = 0;
            foreach (var q in queryTokens)
            {
                if (titleTokens.Any(t => IsTokenMatch(q, t)))
                {
                    score += 2;
                }

                if (descTokens.Any(d => IsTokenMatch(q, d)))
                {
                    score += 1;
                }
            }

            if (score > 0)
            {
                scored.Add((candidate, score));
            }
        }

        return scored
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Item.CreatedAt)
            .Take(3)
            .Select(x => x.Item)
            .ToList();
    }

    private static List<string> TokenizeAndStem(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return WordRegex()
            .Matches(text.ToLowerInvariant())
            .Select(m => m.Value)
            .Where(w => w.Length > 2)
            .Select(w => w.Length > 5 ? w[..^2] : w)
            .Distinct()
            .ToList();
    }

    private static bool IsTokenMatch(string queryStem, string candidateStem)
    {
        return candidateStem.StartsWith(queryStem, StringComparison.Ordinal)
               || queryStem.StartsWith(candidateStem, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"[\p{L}\p{Nd}]+", RegexOptions.Compiled)]
    private static partial Regex WordRegex();
}
