using Popo.MarketData;
using Popo.Portfolio.Position.Builders;
using Popo.MarketData.Contracts.Iss;
using Popo.Portfolio;
using Popo.Portfolio.Position;

namespace Popo.Portfolio.Position;

public sealed class OpenPositionReferenceDataLoader(
    IPortfolioCouponProvider couponProvider,
    IBondReferenceDataProvider bondReferences,
    ICurrencyRatesProvider currencyRatesProvider,
    IPositionBuilderFactory positionBuilderFactory)
{
    public async Task<OpenPositionReferenceData> LoadAsync(
        IReadOnlyList<IGrouping<SecBoard, PortfolioTradeRecord>> groups,
        IReadOnlyDictionary<SecBoard, MoexBond> securities,
        DateOnly asOf,
        CancellationToken cancellationToken)
    {
        var coupons = await LoadCouponsAsync(groups, securities, asOf, cancellationToken);
        var amortizationIds = groups
            .Where(group => positionBuilderFactory.Get(securities[group.Key].BondType) is AmortizingOpenPositionBuilder)
            .Select(group => group.Key.SecId).Distinct(StringComparer.Ordinal).ToArray();
        var amortizations = amortizationIds.Length == 0 ? []
            : await bondReferences.GetAmortizationScheduleAsync(amortizationIds, asOf, cancellationToken);
        var amortizationsBySecId = amortizations.ToLookup(item => item.SecId, StringComparer.Ordinal);
        var currentRates = await LoadCurrentRatesAsync(groups, securities, coupons, asOf, cancellationToken);
        var historicalRates = await LoadHistoricalRatesAsync(groups, securities, coupons, amortizationsBySecId, asOf, cancellationToken);

        return new OpenPositionReferenceData(coupons, amortizationsBySecId, currentRates, currentRates.Concat(historicalRates).ToArray());
    }

    private async Task<ILookup<string, OpenPositionCoupon>> LoadCouponsAsync(
        IReadOnlyList<IGrouping<SecBoard, PortfolioTradeRecord>> groups,
        IReadOnlyDictionary<SecBoard, MoexBond> securities,
        DateOnly asOf,
        CancellationToken cancellationToken)
    {
        var secIds = groups
            .Where(group => positionBuilderFactory.Get(securities[group.Key].BondType) is FloaterOpenPositionBuilder or CurrencyOpenPositionBuilder or AmortizingOpenPositionBuilder)
            .Select(group => group.Key.SecId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var coupons = secIds.Length == 0
            ? []
            : await couponProvider.GetCouponScheduleAsync(secIds, asOf, cancellationToken);
        return coupons.ToLookup(coupon => coupon.SecId, StringComparer.Ordinal);
    }

    private async Task<IReadOnlyList<CurrencyRateRecord>> LoadCurrentRatesAsync(
        IReadOnlyList<IGrouping<SecBoard, PortfolioTradeRecord>> groups,
        IReadOnlyDictionary<SecBoard, MoexBond> securities,
        ILookup<string, OpenPositionCoupon> coupons,
        DateOnly asOf,
        CancellationToken cancellationToken)
    {
        var currencies = groups
            .SelectMany(group => positionBuilderFactory.Get(securities[group.Key].BondType) is CurrencyOpenPositionBuilder or AmortizingOpenPositionBuilder
                ? new[] { group.First().CurrencyId, securities[group.Key].FaceUnit }
                    .Concat(coupons[group.Key.SecId].Select(coupon => coupon.FaceUnit))
                : [group.First().CurrencyId])
            .Where(currency => !string.IsNullOrWhiteSpace(currency) && !PositionCurrencyRates.IsRubleCurrency(currency))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return currencies.Length == 0
            ? []
            : await currencyRatesProvider.GetLatestRatesAsync(currencies, asOf, cancellationToken);
    }

    private async Task<IReadOnlyList<CurrencyRateRecord>> LoadHistoricalRatesAsync(
        IReadOnlyList<IGrouping<SecBoard, PortfolioTradeRecord>> groups,
        IReadOnlyDictionary<SecBoard, MoexBond> securities,
        ILookup<string, OpenPositionCoupon> coupons,
        ILookup<string, BondAmortizationReference> amortizations,
        DateOnly asOf,
        CancellationToken cancellationToken)
    {
        var couponRequests = groups
            .Where(group => positionBuilderFactory.Get(securities[group.Key].BondType) is CurrencyOpenPositionBuilder or AmortizingOpenPositionBuilder)
            .SelectMany(group => coupons[group.Key.SecId]
                .Where(coupon => coupon.CouponDate <= asOf && coupon.CouponDate > group.Min(trade => trade.TradeDate)
                    && !PositionCurrencyRates.IsRubleCurrency(group.First().CurrencyId)
                    && !string.Equals(coupon.FaceUnit, group.First().CurrencyId, StringComparison.OrdinalIgnoreCase))
                .Select(coupon => (Date: coupon.CouponDate, Currency: group.First().CurrencyId)));
        var amortizationRequests = groups
            .Where(group => positionBuilderFactory.Get(securities[group.Key].BondType) is AmortizingOpenPositionBuilder)
            .SelectMany(group => amortizations[group.Key.SecId]
                .Where(item => item.AmortDate > group.Min(trade => trade.TradeDate))
                .Where(item => !string.Equals(item.FaceUnit, group.First().CurrencyId, StringComparison.OrdinalIgnoreCase)
                    && !(PositionCurrencyRates.IsRubleCurrency(item.FaceUnit)
                         && PositionCurrencyRates.IsRubleCurrency(group.First().CurrencyId)))
                .SelectMany(item => new[] { item.FaceUnit, group.First().CurrencyId }
                    .Select(currency => (Date: item.AmortDate, Currency: currency))));
        var requests = couponRequests.Concat(amortizationRequests)
            .Where(request => !string.IsNullOrWhiteSpace(request.Currency) && !PositionCurrencyRates.IsRubleCurrency(request.Currency))
            .GroupBy(request => request.Date);

        var rates = new List<CurrencyRateRecord>();
        foreach (var request in requests)
        {
            var currencies = request.Select(item => item.Currency).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            rates.AddRange(await currencyRatesProvider.GetLatestRatesAsync(currencies, request.Key, cancellationToken));
        }
        return rates;
    }
}

public sealed record OpenPositionReferenceData(
    ILookup<string, OpenPositionCoupon> CouponsBySecId,
    ILookup<string, BondAmortizationReference> AmortizationsBySecId,
    IReadOnlyList<CurrencyRateRecord> CurrentRates,
    IReadOnlyList<CurrencyRateRecord> AllRates);
