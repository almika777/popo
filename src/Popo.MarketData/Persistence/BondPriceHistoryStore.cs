using EFCore.BulkExtensions;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class BondPriceHistoryStore(IDbContextFactory<PopoDbContext> factory) : IBondPriceHistoryStore
{
    public async Task<Dictionary<(string SecId, string BoardId), DateOnly>> GetLatestDatesAsync(CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.MoexHistoryYieldsEntities.AsNoTracking()
            .GroupBy(x => new { x.SecId, x.BoardId })
            .Select(g => new { g.Key.SecId, g.Key.BoardId, MaxDate = g.Max(z => z.TradeDate) })
            .ToDictionaryAsync(x => (x.SecId, x.BoardId), x => x.MaxDate, cancellationToken);
    }

    public async Task InsertAsync(IReadOnlyCollection<MoexHistoryYields> history, CancellationToken cancellationToken)
    {
        var entities = history.Select(x => x.Adapt<MoexHistoryYieldsEntity>()).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertAsync(entities, cancellationToken: cancellationToken);
    }
}
