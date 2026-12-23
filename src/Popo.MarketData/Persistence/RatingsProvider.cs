using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData;
using Popo.Core.Enums;

namespace Popo.MarketData.Persistence;

public class RatingsProvider(IDbContextFactory<PopoDbContext> dbContextFactory) : IRatingsProvider
{
    public async Task<Dictionary<string, RatingsDto>> GetBondRatingsAsync(CancellationToken ct)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        return await db.BondRatings.ToDictionaryAsync(x => x.Isin, x => new RatingsDto(
            x.Isin,
            (CreditRating?)(int?)x.Acra,
            (CreditRating?)(int?)x.Expert,
            (CreditRating?)(int?)x.NRA,
            (CreditRating?)(int?)x.NKR), cancellationToken: ct);
    }
}