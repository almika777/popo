using EFCore.BulkExtensions;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class ActiveMarketSecuritiesStore(IDbContextFactory<PopoDbContext> factory) : IActiveMarketSecuritiesStore
{
    public async Task<IReadOnlyList<ActiveMarketSecurity>> GetByBoardsAsync(
        IReadOnlyCollection<string> boardIds, CancellationToken cancellationToken)
    {
        var boards = boardIds.ToArray();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.ActiveSecEntities.AsNoTracking()
            .Where(x => boards.Contains(x.PrimaryBoardId))
            .Select(x => new ActiveMarketSecurity(x.SecId, x.PrimaryBoardId)).ToListAsync(cancellationToken);
    }

    public async Task UpsertAsync(IReadOnlyCollection<SecDescription> securities, CancellationToken cancellationToken)
    {
        var entities = securities.Select(x => x.Adapt<SecInfoEntity>()).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities,
            config => { config.UpdateByProperties = [nameof(SecInfoEntity.SecId)]; }, cancellationToken: cancellationToken);
    }
}
