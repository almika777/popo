using Popo.Core.MarketData;
using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.Recommendations;

namespace Popo.Storage.Providers;

public sealed class CashFlowInputsProvider(IDbContextFactory<PopoDbContext> contextFactory) : ICashFlowInputsProvider
{
    private readonly IDbContextFactory<PopoDbContext> _contextFactory = contextFactory;

    public Task<IReadOnlyCollection<CurrencyCouponSource>> GetCouponsAsync(string secId, string isin, CancellationToken cancellationToken)
        => GetCouponsCoreAsync(secId, isin, cancellationToken);

    private async Task<IReadOnlyCollection<CurrencyCouponSource>> GetCouponsCoreAsync(string secId, string isin, CancellationToken cancellationToken)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.MoexCouponsEntities.AsNoTracking()
            .Where(x => x.SecId == secId && x.Isin == isin)
            .OrderBy(x => x.SecId).ThenBy(x => x.Isin).ThenBy(x => x.CouponDate)
            .Select(x => new CurrencyCouponSource(
                new BondCouponSource(x.CouponDate, x.StartDate, x.Value, x.FaceValue > 0d ? x.FaceValue : x.InitialFaceValue, x.ValuePercent), x.FaceUnit))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<CurrencyPrincipalSource>> GetPrincipalsAsync(string secId, string isin, CancellationToken cancellationToken)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.MoexAmortsEntities.AsNoTracking()
            .Where(x => x.SecId == secId && x.Isin == isin)
            .OrderBy(x => x.SecId).ThenBy(x => x.Isin).ThenBy(x => x.AmortDate)
            .Select(x => new CurrencyPrincipalSource(
                new BondPrincipalSource(x.AmortDate, x.Value, x.ValuePercent, x.InitialFaceValue), x.FaceUnit))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, double>> GetRatesAsync(DateOnly settlementDate, CancellationToken cancellationToken)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(cancellationToken);
        var date = await db.CurrencyRates.AsNoTracking().Where(x => x.RateDate <= settlementDate)
            .MaxAsync(x => (DateOnly?)x.RateDate, cancellationToken);
        if (date is null) return new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var rates = await db.CurrencyRates.AsNoTracking().Where(x => x.RateDate == date.Value)
            .Select(x => new { x.CurrencyCode, x.UnitRate }).ToListAsync(cancellationToken);
        return rates.ToDictionary(x => x.CurrencyCode, x => x.UnitRate, StringComparer.OrdinalIgnoreCase);
    }
}
