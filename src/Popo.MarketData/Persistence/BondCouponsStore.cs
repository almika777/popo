using EFCore.BulkExtensions;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class BondCouponsStore(IDbContextFactory<PopoDbContext> factory) : IBondCouponsStore
{
    public async Task UpsertAsync(IReadOnlyCollection<MoexBondization.MoexBondCoupons> coupons, CancellationToken cancellationToken)
    {
        var entities = coupons.Select(x => x.Adapt<MoexCouponsEntity>()).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities, new BulkConfig
        {
            UpdateByProperties = [nameof(MoexCouponsEntity.SecId), nameof(MoexCouponsEntity.CouponDate)],
            PropertiesToExcludeOnUpdate = [nameof(MoexCouponsEntity.SecId), nameof(MoexCouponsEntity.CouponDate)]
        }, cancellationToken: cancellationToken);
    }
}
