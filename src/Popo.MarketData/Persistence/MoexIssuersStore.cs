using EFCore.BulkExtensions;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class MoexIssuersStore(IDbContextFactory<PopoDbContext> factory) : IMoexIssuersStore
{
    public async Task UpsertAsync(IReadOnlyCollection<MoexEmitentDescription> issuers, CancellationToken cancellationToken)
    {
        var entities = issuers.Select(x => x.Adapt<MoexEmitentEntity>()).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities, config =>
        {
            config.UpdateByProperties = [nameof(MoexEmitentEntity.Id)];
            config.PropertiesToExcludeOnUpdate = [nameof(MoexEmitentEntity.Id)];
        }, cancellationToken: cancellationToken);
    }
}
