using Popo.Core.MarketData;
using Popo.Core;

namespace Popo.Recommendations;



public sealed class CurrencyCashFlowProvider(ICashFlowInputsProvider inputs) : ICashFlowProvider
{
    public async Task<BondYieldSchedule?> GetYieldSchedule(BondYieldRequest request, CancellationToken ct)
    {
        var coupons = await inputs.GetCouponsAsync(request.SecId, request.Isin, ct);
        var rates = await inputs.GetRatesAsync(request.SettlementDate, ct);
        return CurrencyBondYieldScheduleBuilder.TryBuild(request, coupons, rates);
    }
}

public sealed class FallbackCashFlowProvider(ICashFlowInputsProvider inputs) : ICashFlowProvider
{
    public async Task<BondYieldSchedule?> GetYieldSchedule(BondYieldRequest request, CancellationToken ct)
    {
        var coupons = await inputs.GetCouponsAsync(request.SecId, request.Isin, ct);
        var principals = await inputs.GetPrincipalsAsync(request.SecId, request.Isin, ct);
        var rates = await inputs.GetRatesAsync(request.SettlementDate, ct);
        return FallbackBondYieldScheduleBuilder.TryBuild(request, coupons, principals, rates);
    }
}

internal static class AmortizingBondYieldScheduleBuilder
{
    public static BondYieldSchedule? TryBuild(BondYieldRequest request, IReadOnlyCollection<CurrencyCouponSource> coupons,
        IReadOnlyCollection<CurrencyPrincipalSource> principals)
    {
        var prepared = CashFlowProviderBuilder.PrepareRuble(request, coupons, principals);
        return prepared is null ? null : BuildPrepared(prepared.Value.Request, prepared.Value.Coupons, prepared.Value.Principals);
    }

    internal static BondYieldSchedule? BuildPrepared(BondYieldRequest request, IReadOnlyCollection<BondCouponSource> coupons,
        IReadOnlyCollection<BondPrincipalSource> principalPayments)
    {
        const double daysInYear = 365d;
        const double tolerance = 1e-8;
        if (!BondYieldCashFlowBuilder.IsValidRequest(request) || !BondYieldCashFlowBuilder.HasExpectedCoupon(request, coupons)) return null;
        var events = new List<AmortizingCashFlowEvent>();
        var remainingFace = request.SettlementFaceValue;
        foreach (var principal in principalPayments.Where(x => x.Date > request.SettlementDate && x.Date <= request.YieldDate).OrderBy(x => x.Date))
        {
            var amount = ResolvePrincipalAmount(principal);
            if (amount is null || amount.Value > remainingFace + tolerance) return null;
            var appliedAmount = Math.Min(amount.Value, remainingFace);
            if (appliedAmount > tolerance)
            {
                events.Add(new(new CashFlow(appliedAmount, principal.Date), BondYieldCashFlowType.Amortization, false));
                remainingFace -= appliedAmount;
            }
        }
        if (remainingFace < -tolerance) return null;
        remainingFace = Math.Max(0d, remainingFace);
        if (request.YieldDateType == BondYieldDateType.Maturity && request.RequiresExplicitRedemption && remainingFace > tolerance) return null;

        var orderedCoupons = coupons.OrderBy(x => x.Date).ToArray();
        if (request.RequiresCouponSchedule && orderedCoupons.Length == 0) return null;
        double? priorRate = null;
        var foundFuture = false;
        BondCouponSource? offerCoupon = null;
        double? offerRate = null;
        foreach (var coupon in orderedCoupons)
        {
            if (coupon.PeriodStartDate >= coupon.Date) return null;
            var coversOffer = request.YieldDateType == BondYieldDateType.Offer && coupon.PeriodStartDate < request.YieldDate && coupon.Date > request.YieldDate;
            if (coupon.Date > request.YieldDate && !coversOffer) continue;
            var faceAtCoupon = coupon.Date <= request.SettlementDate ? coupon.FaceValue : FaceBeforeDate(request, principalPayments, coupon.Date);
            if (!double.IsFinite(faceAtCoupon) || faceAtCoupon <= 0d) return null;
            var fraction = (coupon.Date.DayNumber - coupon.PeriodStartDate.DayNumber) / daysInYear;
            var rate = BondYieldCashFlowBuilder.ResolveAnnualRate(coupon, faceAtCoupon, fraction, priorRate);
            if (rate is null) { if (coupon.Date > request.SettlementDate) return null; continue; }
            priorRate = rate;

            if (coversOffer) { offerCoupon = coupon; offerRate = rate; continue; }
            if (coupon.Date <= request.SettlementDate) continue;
            foundFuture = true;
            var amount = coupon.Value ?? faceAtCoupon * rate.Value * fraction;
            if (!double.IsFinite(amount) || amount < 0d) return null;
            if (amount > tolerance) events.Add(new(new CashFlow(amount, coupon.Date), BondYieldCashFlowType.Coupon,
                coupon.Value is null && coupon.AnnualRatePercent is null));
        }
        if (request.RequiresCouponSchedule && !foundFuture && offerCoupon is null) return null;
        if (request.YieldDateType == BondYieldDateType.Offer && !orderedCoupons.Any(x => x.Date == request.YieldDate))
        {
            if (request.RequiresCouponSchedule && (offerCoupon is null || offerRate is null)) return null;
            if (offerCoupon is not null && offerRate is not null)
            {
                var days = request.YieldDate.DayNumber - offerCoupon.PeriodStartDate.DayNumber;
                var accrued = remainingFace * offerRate.Value * days / daysInYear;
                if (!double.IsFinite(accrued) || accrued < 0d) return null;
                if (accrued > tolerance) events.Add(new(new CashFlow(accrued, request.YieldDate), BondYieldCashFlowType.Coupon,
                    offerCoupon.Value is null && offerCoupon.AnnualRatePercent is null));
            }
        }
        var redemption = request.YieldDateType == BondYieldDateType.Offer ? remainingFace * request.OfferPricePercent!.Value / 100d : remainingFace;
        if (!double.IsFinite(redemption) || redemption < 0d) return null;
        if (redemption > tolerance) events.Add(new(new CashFlow(redemption, request.YieldDate), BondYieldCashFlowType.Redemption, false));
        var orderedEvents = events.OrderBy(x => x.Flow.Date).ThenBy(x => x.Type).ToArray();
        if (orderedEvents.Length == 0) return null;
        var details = orderedEvents.Select(x => new BondYieldCashFlow(x.Flow.Date, x.Flow.ValueInRub, x.Type, x.IsProjected)).ToArray();
        return new BondYieldSchedule(request.YieldDate, request.YieldDateType, request.SettlementFaceValue,
            orderedEvents.Select(x => x.Flow).ToArray(), details);
    }

    private static double? ResolvePrincipalAmount(BondPrincipalSource principal)
    {
        if (principal.Value is { } value) return double.IsFinite(value) && value >= 0d ? value : null;
        if (principal.ValuePercent is not { } percent || !double.IsFinite(percent) || percent < 0d ||
            !double.IsFinite(principal.InitialFaceValue) || principal.InitialFaceValue <= 0d) return null;
        var amount = principal.InitialFaceValue * percent / 100d;
        return double.IsFinite(amount) && amount >= 0d ? amount : null;
    }

    private static double FaceBeforeDate(BondYieldRequest request, IReadOnlyCollection<BondPrincipalSource> principalPayments, DateOnly date)
    {
        var face = request.SettlementFaceValue;
        foreach (var principal in principalPayments.Where(x => x.Date > request.SettlementDate && x.Date < date).OrderBy(x => x.Date))
        {
            var amount = ResolvePrincipalAmount(principal);
            if (amount is null) return double.NaN;
            face -= amount.Value;
        }
        return face;
    }

    private readonly record struct AmortizingCashFlowEvent(CashFlow Flow, BondYieldCashFlowType Type, bool IsProjected);
}

internal static class CurrencyBondYieldScheduleBuilder
{
    public static BondYieldSchedule? TryBuild(BondYieldRequest request, IReadOnlyCollection<CurrencyCouponSource> coupons,
        IReadOnlyDictionary<string, double> rates)
    {
        var converted = CashFlowProviderBuilder.Convert(request, coupons, [], rates);
        return converted is null ? null : DefaultBondYieldScheduleBuilder.BuildPrepared(converted.Value.Request, converted.Value.Coupons);
    }
}

internal static class FallbackBondYieldScheduleBuilder
{
    public static BondYieldSchedule? TryBuild(BondYieldRequest request, IReadOnlyCollection<CurrencyCouponSource> coupons,
        IReadOnlyCollection<CurrencyPrincipalSource> principals, IReadOnlyDictionary<string, double> rates)
    {
        var converted = CashFlowProviderBuilder.Convert(request, coupons, principals, rates);
        return converted is null ? null : AmortizingBondYieldScheduleBuilder.BuildPrepared(converted.Value.Request, converted.Value.Coupons, converted.Value.Principals);
    }
}

internal static class CashFlowProviderBuilder
{
    public static (BondYieldRequest Request, IReadOnlyCollection<BondCouponSource> Coupons)? PrepareRubleCoupons(
        BondYieldRequest request, IReadOnlyCollection<CurrencyCouponSource> source)
    {
        if (!IsRuble(request.FaceUnit) || !IsRuble(request.SettlementCurrency)) return null;
        var coupons = new List<BondCouponSource>(source.Count);
        foreach (var item in source)
        {
            if (!IsRuble(item.Currency)) return null;
            coupons.Add(item.Coupon);
        }
        return (request, coupons);
    }

    public static (BondYieldRequest Request, IReadOnlyCollection<BondCouponSource> Coupons,
        IReadOnlyCollection<BondPrincipalSource> Principals)? PrepareRuble(BondYieldRequest request,
        IReadOnlyCollection<CurrencyCouponSource> sourceCoupons, IReadOnlyCollection<CurrencyPrincipalSource> sourcePrincipals)
    {
        var prepared = PrepareRubleCoupons(request, sourceCoupons);
        if (prepared is null) return null;
        var principals = new List<BondPrincipalSource>(sourcePrincipals.Count);
        foreach (var item in sourcePrincipals)
        {
            if (!IsRuble(item.Currency)) return null;
            principals.Add(item.Principal);
        }
        return (request, prepared.Value.Coupons, principals);
    }

    public static (BondYieldRequest Request, IReadOnlyCollection<BondCouponSource> Coupons,
        IReadOnlyCollection<BondPrincipalSource> Principals)? Convert(BondYieldRequest request,
        IReadOnlyCollection<CurrencyCouponSource> sourceCoupons, IReadOnlyCollection<CurrencyPrincipalSource> sourcePrincipals,
        IReadOnlyDictionary<string, double> rates)
    {
        var coupons = new List<BondCouponSource>(sourceCoupons.Count);
        foreach (var item in sourceCoupons)
        {
            var factor = GetFactor(item.Currency, request.SettlementCurrency, rates);
            if (factor is null) return null;
            coupons.Add(item.Coupon with { Value = Scale(item.Coupon.Value, factor.Value), FaceValue = item.Coupon.FaceValue * factor.Value });
        }
        var principals = new List<BondPrincipalSource>(sourcePrincipals.Count);
        foreach (var item in sourcePrincipals)
        {
            var factor = GetFactor(item.Currency, request.SettlementCurrency, rates);
            if (factor is null) return null;
            principals.Add(item.Principal with { Value = Scale(item.Principal.Value, factor.Value), InitialFaceValue = item.Principal.InitialFaceValue * factor.Value });
        }
        var faceFactor = GetFactor(request.FaceUnit, request.SettlementCurrency, rates);
        if (faceFactor is null) return null;
        return (request with { SettlementFaceValue = request.SettlementFaceValue * faceFactor.Value }, coupons, principals);
    }

    private static double? GetFactor(string? sourceCurrency, string? settlementCurrency, IReadOnlyDictionary<string, double> rates)
    {
        var source = Normalize(sourceCurrency);
        var settlement = Normalize(settlementCurrency);
        if (source is null || settlement is null) return null;
        var sourceRate = Rate(source, rates);
        var settlementRate = Rate(settlement, rates);
        if (sourceRate is null || settlementRate is null) return null;
        var factor = sourceRate.Value / settlementRate.Value;
        return double.IsFinite(factor) && factor > 0d ? factor : null;
    }

    private static double? Rate(string currency, IReadOnlyDictionary<string, double> rates)
    {
        if (currency == "RUB") return 1d;
        foreach (var pair in rates)
            if (Normalize(pair.Key) == currency && double.IsFinite(pair.Value) && pair.Value > 0d)
                return pair.Value;
        return null;
    }

    private static string? Normalize(string? currency)
    {
        var value = currency?.Trim();
        if (string.IsNullOrEmpty(value)) return null;
        return value.Equals("RUB", StringComparison.OrdinalIgnoreCase)
               || value.Equals("SUR", StringComparison.OrdinalIgnoreCase)
               || value.Equals("RUR", StringComparison.OrdinalIgnoreCase)
            ? "RUB"
            : value.ToUpperInvariant();
    }

    private static bool IsRuble(string? currency) => Normalize(currency) == "RUB";

    private static double? Scale(double? value, double factor)
    {
        if (value is null) return null;
        var scaled = value.Value * factor;
        return double.IsFinite(scaled) ? scaled : double.NaN;
    }
}
