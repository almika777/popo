using EFCore.BulkExtensions;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class MoexBondDescriptionsStore(IDbContextFactory<PopoDbContext> factory) : IMoexBondDescriptionsStore
{
    public async Task UpsertAsync(IReadOnlyCollection<MoexBondDescription> bonds, CancellationToken cancellationToken)
    {
        var entities = bonds.Select(description =>
        {
            var entity = description.Adapt<MoexBondEntity>();
            entity.Id = Guid.CreateVersion7();
            entity.Updated = DateTimeOffset.UtcNow;
            entity.FaceUnit = entity.FaceUnit == "SUR" ? "RUB" : entity.FaceUnit;
            return entity;
        }).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities, config =>
        {
            config.UpdateByProperties = [nameof(MoexBondEntity.SecId)];
            config.PropertiesToExcludeOnUpdate = [nameof(MoexBondEntity.Id)];
        }, cancellationToken: cancellationToken);
    }
}
