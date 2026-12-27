using EFCore.BulkExtensions;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class BondAmortizationsStore(IDbContextFactory<PopoDbContext> factory) : IBondAmortizationsStore
{
    public async Task UpsertAsync(IReadOnlyCollection<MoexBondization.MoexBondAmortizations> amortizations, CancellationToken cancellationToken)
    {
        var entities = amortizations.Select(x => x.Adapt<MoexAmortsEntity>()).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities, new BulkConfig
        {
            UpdateByProperties = [nameof(MoexAmortsEntity.SecId), nameof(MoexAmortsEntity.AmortDate)],
            PropertiesToExcludeOnUpdate = [nameof(MoexAmortsEntity.SecId), nameof(MoexAmortsEntity.AmortDate)]
        }, cancellationToken: cancellationToken);
    }
}
