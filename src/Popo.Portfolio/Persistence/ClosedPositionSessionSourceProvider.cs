using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.Portfolio.ClosedSessions;
using Popo.Storage.Entities;
using Popo.MarketData;

namespace Popo.Portfolio.Persistence;

public sealed class ClosedPositionSessionSourceProvider(
    IDbContextFactory<PopoDbContext> dbContextFactory,
    IBondReferenceDataProvider bondReferences,
    ICurrencyRateHistoryProvider rateHistory)
    : IClosedPositionSessionSourceProvider
{
    /// <summary>Читает согласованные сделки и связанные данные для расчёта сессий на указанную дату.</summary>
    public async Task<IReadOnlyList<ClosedSessionInstrument>> GetAsync(DateOnly asOf,
        CancellationToken cancellationToken)
    {
        await using var snapshot = await DatabaseReadSnapshot.CreateAsync(dbContextFactory, cancellationToken);
        var db = DatabaseReadSnapshot.GetContext(snapshot);
        var trades = await db.PortfolioTrades.AsNoTracking()
            .Where(x => x.TradeDate <= asOf)
            .OrderBy(x => x.TradeDate)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        if (trades.Count == 0)
        {
            await snapshot.CommitAsync(cancellationToken);
            return [];
        }

        var secIds = trades.Select(x => x.SecId).Distinct().ToArray();
        // Будущая дата выплаты нужна, если сессия закончилась внутри этого купонного периода.
        var references = await bondReferences.GetReferencesAsync(secIds, asOf, snapshot, cancellationToken);
        var currencies = trades.Select(x => x.CurrencyId)
            .Concat(references.Coupons.Select(x => x.FaceUnit))
            .Concat(references.Amortizations.Select(x => x.FaceUnit))
            .Distinct().ToArray();
        var rates = await rateHistory.GetHistoryAsync(currencies, asOf, snapshot, cancellationToken);
        await snapshot.CommitAsync(cancellationToken);
        return BuildInstruments(new ClosedSessionSourceData(trades, references.Bonds, references.Securities,
            references.Coupons, references.Amortizations, rates));
    }

    private static IReadOnlyList<ClosedSessionInstrument> BuildInstruments(ClosedSessionSourceData sourceData)
    {
        var bondsBySecId = sourceData.Bonds.ToDictionary(x => x.SecId);
        var securitiesBySecId = sourceData.Securities
            .GroupBy(x => x.SecId)
            .ToDictionary(group => group.Key, group => group.OrderBy(x => x.BoardId).ToArray());
        var couponsBySecId = sourceData.Coupons
            .GroupBy(x => x.SecId)
            .ToDictionary(group => group.Key, group => group.OrderBy(x => x.CouponDate).ToArray());
        var amortizationsBySecId = sourceData.Amortizations
            .GroupBy(x => x.SecId)
            .ToDictionary(group => group.Key, group => group.OrderBy(x => x.AmortDate).ToArray());
        var currencyRates = sourceData.Rates
            .Select(x => new ClosedSessionCurrencyRate(x.RateDate, x.CurrencyId, x.RateToRub))
            .ToArray();

        var results = new List<ClosedSessionInstrument>();
        foreach (var group in sourceData.Trades.GroupBy(x => (x.SecId, x.BoardId, x.CurrencyId)))
        {
            var bond = bondsBySecId.GetValueOrDefault(group.Key.SecId);
            var securities = securitiesBySecId.GetValueOrDefault(group.Key.SecId) ?? [];
            var security = SelectSecurity(securities, group.Key.BoardId);
            var schedule = couponsBySecId.GetValueOrDefault(group.Key.SecId) ?? [];
            var amortizations = amortizationsBySecId.GetValueOrDefault(group.Key.SecId) ?? [];

            var instrument =
                BuildClosedSessionInstrument(group, bond, security, schedule, amortizations, currencyRates);
            results.Add(instrument);
        }

        return results;
    }

    private static BondSecurityReference? SelectSecurity(
        IReadOnlyList<BondSecurityReference> securities,
        string boardId)
        => securities.FirstOrDefault(x => x.BoardId == boardId) ?? securities.FirstOrDefault();

    private static ClosedSessionInstrument BuildClosedSessionInstrument(
        IGrouping<(string SecId, string BoardId, string CurrencyId), PortfolioTradeEntity> group,
        BondReference? bond,
        BondSecurityReference? security,
        BondCouponReference[] schedule,
        BondAmortizationReference[] amortizations,
        ClosedSessionCurrencyRate[] currencyRates)
    {
        var faceUnit = bond?.FaceUnit ?? security?.FaceUnit ?? schedule.FirstOrDefault()?.FaceUnit ?? "";
        var initial = bond?.InitialFaceValue ?? schedule.FirstOrDefault()?.InitialFaceValue
            ?? amortizations.FirstOrDefault()?.InitialFaceValue ?? 0;

        return new ClosedSessionInstrument(
            group.Key.SecId,
            group.Key.BoardId,
            group.Key.CurrencyId,
            bond?.ShortName ?? security?.ShortName ?? group.Key.SecId,
            faceUnit,
            bond?.BondType ?? security?.BondType ?? "",
            bond?.BondSubType ?? security?.BondSubType ?? "",
            bond?.CouponFrequency, initial, bond?.MatDate ?? security?.MatDate,
            group.Select(x => new ClosedSessionTrade(x.Id, x.TradeDate, x.Side, x.Quantity,
                x.Price, x.Commission, x.AccruedInterest)).ToArray(),
            schedule.Select(x => new ClosedSessionCoupon(x.StartDate, x.CouponDate,
                x.Value, x.ValueInRub, x.FaceUnit, x.RecordDate)).ToArray(),
            amortizations.Select(x => new ClosedSessionAmortization(x.AmortDate,
                x.Value, x.ValueInRub, x.ValuePercent,
                x.InitialFaceValue, x.FaceUnit)).ToArray(), currencyRates);
    }

    private sealed record ClosedSessionSourceData(
        IReadOnlyList<PortfolioTradeEntity> Trades,
        IReadOnlyList<BondReference> Bonds,
        IReadOnlyList<BondSecurityReference> Securities,
        IReadOnlyList<BondCouponReference> Coupons,
        IReadOnlyList<BondAmortizationReference> Amortizations,
        IReadOnlyList<CurrencyRateRecord> Rates);
}



