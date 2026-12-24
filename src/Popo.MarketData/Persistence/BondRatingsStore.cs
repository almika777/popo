using Microsoft.EntityFrameworkCore;
using Popo.Core.Enums;
using Popo.MarketData.Contracts;
using Popo.Storage;
using Popo.Storage.Entities;

namespace Popo.MarketData.Persistence;

public sealed class BondRatingsStore(IDbContextFactory<PopoDbContext> factory) : IBondRatingsStore
{
    private static readonly Dictionary<string, CreditRating> RatingMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AAA"] = CreditRating.AAA, ["AAA-"] = CreditRating.AAA_minus, ["AA+"] = CreditRating.AA_plus, ["AA"] = CreditRating.AA,
        ["AA-"] = CreditRating.AA_minus, ["A+"] = CreditRating.A_plus, ["A"] = CreditRating.A, ["A-"] = CreditRating.A_minus,
        ["BBB+"] = CreditRating.BBB_plus, ["BBB"] = CreditRating.BBB, ["BBB-"] = CreditRating.BBB_minus,
        ["BB+"] = CreditRating.BB_plus, ["BB"] = CreditRating.BB, ["BB-"] = CreditRating.BB_minus,
        ["B+"] = CreditRating.B_plus, ["B"] = CreditRating.B, ["B-"] = CreditRating.B_minus,
        ["CC"] = CreditRating.CC, ["C"] = CreditRating.C, ["D"] = CreditRating.D
    };

    public async Task ReplaceAsync(IReadOnlyCollection<CbondSecurityDto> ratings, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var entities = ratings.Where(x => !string.IsNullOrWhiteSpace(x.Isin))
            .DistinctBy(x => x.Isin.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(x => new BondRatingEntity
            {
                Isin = x.Isin.Trim(),
                Acra = ParseRating(x.Ratings.FirstOrDefault(r => r.SourceName.Equals("Acra", StringComparison.OrdinalIgnoreCase))?.RatingName),
                Expert = ParseRating(x.Ratings.FirstOrDefault(r => r.SourceName.Equals("Expert", StringComparison.OrdinalIgnoreCase))?.RatingName),
                NRA = ParseRating(x.Ratings.FirstOrDefault(r => r.SourceName.Equals("nra", StringComparison.OrdinalIgnoreCase))?.RatingName),
                NKR = ParseRating(x.Ratings.FirstOrDefault(r => r.SourceName.Equals("ncr", StringComparison.OrdinalIgnoreCase))?.RatingName),
                CreatedAt = now, UpdatedAt = now
            }).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        db.BondRatings.RemoveRange(db.BondRatings);
        await db.BondRatings.AddRangeAsync(entities, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    internal static CreditRating? ParseRating(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var normalized = value.ToUpperInvariant().Replace("(RU.SF)", "").Replace("(RU)", "")
            .Replace(".RU", "").Replace(".SF", "").Replace("|RU|", "");
        if (normalized.StartsWith("RU", StringComparison.Ordinal)) normalized = normalized[2..];
        return RatingMap.GetValueOrDefault(normalized);
    }
}
