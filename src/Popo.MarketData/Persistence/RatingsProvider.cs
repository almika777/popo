using Popo.Core.Enums;
using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData;

namespace Popo.MarketData.Persistence;

public class RatingsProvider(IDbContextFactory<PopoDbContext> dbContextFactory) : IRatingsProvider
{
    public async Task<Dictionary<string, RatingsDto>> GetBondRatingsAsync(CancellationToken ct)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(ct);
        return await db.BondRatings.ToDictionaryAsync(x => x.Isin, x => new RatingsDto(
            x.Isin,
            x.Acra,
            x.Expert,
            x.NRA,
            x.NKR), cancellationToken: ct);
    }
}