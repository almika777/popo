using Microsoft.EntityFrameworkCore;
using Popo.Core;
using Popo.Storage;

namespace Popo.MarketData.Persistence;

public sealed class BondReferenceDataProvider(IDbContextFactory<PopoDbContext> factory)
    : IBondReferenceDataProvider
{
    public async Task<BondReferenceData> GetReferencesAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, IReadSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var db = DatabaseReadSnapshot.GetContext(snapshot);
        var bonds = await db.MoexBonds.AsNoTracking().Where(x => secIds.Contains(x.SecId))
            .Select(x => new BondReference(x.SecId, x.ShortName, x.FaceUnit, x.BondType,
                x.BondSubType, x.CouponFrequency, x.InitialFaceValue, x.MatDate))
            .ToListAsync(cancellationToken);
        var securities = await db.MoexBondSecurities.AsNoTracking().Where(x => secIds.Contains(x.SecId))
            .Select(x => new BondSecurityReference(x.SecId, x.BoardId, x.ShortName, x.FaceUnit,
                x.BondType, x.BondSubType, x.MatDate))
            .ToListAsync(cancellationToken);
        var coupons = await db.MoexCouponsEntities.AsNoTracking().Where(x => secIds.Contains(x.SecId))
            .Select(x => new BondCouponReference(x.SecId, x.StartDate, x.CouponDate, x.RecordDate,
                x.Value, x.ValueInRub, x.FaceUnit, x.InitialFaceValue))
            .ToListAsync(cancellationToken);
        var amortizations = await db.MoexAmortsEntities.AsNoTracking()
            .Where(x => secIds.Contains(x.SecId) && x.AmortDate <= asOf)
            .Select(x => new BondAmortizationReference(x.SecId, x.AmortDate, x.Value, x.ValueInRub,
                x.ValuePercent, x.InitialFaceValue, x.FaceUnit))
            .ToListAsync(cancellationToken);
        return new(bonds, securities, coupons, amortizations);
    }

    public async Task<IReadOnlyList<BondCouponReference>> GetCouponScheduleAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, CancellationToken cancellationToken)
    {
        if (secIds.Count == 0) return [];

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.MoexCouponsEntities.AsNoTracking()
            .Where(x => secIds.Contains(x.SecId) && x.StartDate <= asOf)
            .OrderBy(x => x.SecId).ThenBy(x => x.CouponDate)
            .Select(x => new BondCouponReference(x.SecId, x.StartDate, x.CouponDate, x.RecordDate,
                x.Value, x.ValueInRub, x.FaceUnit, x.InitialFaceValue))
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<BondAmortizationReference>> GetAmortizationScheduleAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, CancellationToken cancellationToken)
    {
        if (secIds.Count == 0) return [];

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await db.MoexAmortsEntities.AsNoTracking()
            .Where(x => secIds.Contains(x.SecId) && x.AmortDate <= asOf)
            .OrderBy(x => x.SecId).ThenBy(x => x.AmortDate)
            .Select(x => new BondAmortizationReference(x.SecId, x.AmortDate, x.Value, x.ValueInRub,
                x.ValuePercent, x.InitialFaceValue, x.FaceUnit))
            .ToListAsync(cancellationToken);
    }
}
