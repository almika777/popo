using Popo.MarketData;
using Popo.Recommendations;
using Popo.Storage.Entities;
using Popo.Storage.Entities.Moex;

namespace Popo.Recommendations.Persistence;

public class CashFlowProvider(ICashFlowInputsProvider inputs) : ICashFlowProvider
{
    public async Task<BondYieldSchedule?> GetYieldSchedule(
        BondYieldRequest request,
        CancellationToken ct)
    {
        var coupons = await inputs.GetCouponsAsync(request.SecId, request.Isin, ct);
        var amortizations = await inputs.GetPrincipalsAsync(request.SecId, request.Isin, ct);
        var rates = await inputs.GetRatesAsync(request.SettlementDate, ct);
        var converted = CashFlowProviderBuilder.Convert(request, coupons, amortizations, rates);
        return converted is null
            ? null
            : BondYieldCashFlowBuilder.TryBuild(converted.Value.Request, converted.Value.Coupons, converted.Value.Principals);
    }

    internal static void CompleteFutureCoupons(
        List<MoexCouponsEntity> coupons,
        IReadOnlyList<MoexAmortsEntity> amorts,
        DateOnly today,
        int? couponFrequency = null)
    {
        double? lastKnownPercent = null;

        foreach (var coupon in coupons.OrderBy(x => x.CouponDate))
        {
            var faceValue = GetFaceValueBeforeAmortization(coupon, amorts);
            var couponPeriodFraction = GetCouponPeriodFraction(coupon, couponFrequency);

            if (coupon.Value is not null)
            {
                if (faceValue > 0)
                    lastKnownPercent = coupon.Value.Value / faceValue * 100d / couponPeriodFraction;

                continue;
            }

            if (coupon.ValuePercent is not null)
            {
                lastKnownPercent = coupon.ValuePercent;

                if (coupon.CouponDate > today)
                    coupon.Value = faceValue * coupon.ValuePercent.Value / 100d * couponPeriodFraction;

                continue;
            }

            if (coupon.CouponDate <= today || lastKnownPercent is null)
                continue;

            coupon.ValuePercent = lastKnownPercent;
            coupon.Value = faceValue * lastKnownPercent.Value / 100d * couponPeriodFraction;
        }
    }

    internal static List<CashFlow> ConvertFutureCouponsToRub(
        IEnumerable<MoexCouponsEntity> coupons,
        IReadOnlyDictionary<string, CurrencyRateEntity> rates,
        DateOnly today)
    {
        var cashFlows = new List<CashFlow>();

        foreach (var coupon in coupons
                     .Where(x => x.CouponDate > today && x.Value is not null)
                     .OrderBy(x => x.CouponDate))
        {
            if (!TryGetCurrencyRate(coupon.FaceUnit, rates, out var unitRate))
                continue;

            cashFlows.Add(new CashFlow(coupon.Value!.Value * unitRate, coupon.CouponDate));
        }

        return cashFlows;
    }

    internal static List<CashFlow> ConvertFutureCashFlowsToRub(
        IEnumerable<MoexCouponsEntity> coupons,
        IReadOnlyList<MoexAmortsEntity> amorts,
        IReadOnlyDictionary<string, CurrencyRateEntity> rates,
        DateOnly today)
    {
        var cashFlows = ConvertFutureCouponsToRub(coupons, rates, today);
        var futureAmortizations = amorts
            .Where(x => x.AmortDate > today)
            .OrderBy(x => x.AmortDate);

        foreach (var amortization in futureAmortizations)
        {
            var amortizationValue = GetAmortizationValue(amortization);
            if (amortizationValue is null ||
                !TryGetCurrencyRate(amortization.FaceUnit, rates, out var unitRate))
            {
                continue;
            }

            cashFlows.Add(new CashFlow(
                amortizationValue.Value * unitRate,
                amortization.AmortDate));
        }

        return cashFlows.OrderBy(x => x.Date).ToList();
    }

    private static double GetFaceValueBeforeAmortization(
        MoexCouponsEntity coupon,
        IReadOnlyList<MoexAmortsEntity> amorts)
    {
        var initialFaceValue = coupon.InitialFaceValue > 0
            ? coupon.InitialFaceValue
            : coupon.FaceValue;

        var amortizedValue = amorts
            .Where(x => x.SecId == coupon.SecId && x.Isin == coupon.Isin && x.AmortDate < coupon.CouponDate)
            .Sum(x => x.Value ?? (x.ValuePercent is not null
                ? x.InitialFaceValue * x.ValuePercent.Value / 100d
                : 0d));

        return Math.Max(0d, initialFaceValue - amortizedValue);
    }

    private static double GetCouponPeriodFraction(MoexCouponsEntity coupon, int? couponFrequency)
    {
        var periodDays = coupon.CouponDate.DayNumber - coupon.StartDate.DayNumber;
        if (periodDays > 0)
            return periodDays / 365d;

        return couponFrequency is > 0
            ? 1d / couponFrequency.Value
            : 1d;
    }

    private static double? GetAmortizationValue(MoexAmortsEntity amortization)
    {
        if (amortization.Value is not null)
            return amortization.Value;

        if (amortization.ValuePercent is not null)
        {
            var initialFaceValue = amortization.InitialFaceValue > 0
                ? amortization.InitialFaceValue
                : amortization.FaceValue;

            return initialFaceValue * amortization.ValuePercent.Value / 100d;
        }

        return null;
    }

    private static bool TryGetCurrencyRate(
        string currency,
        IReadOnlyDictionary<string, CurrencyRateEntity> rates,
        out double unitRate)
    {
        if (string.Equals(currency, "RUB", StringComparison.OrdinalIgnoreCase)
            || string.Equals(currency, "SUR", StringComparison.OrdinalIgnoreCase))
        {
            unitRate = 1d;
            return true;
        }

        var rate = rates.FirstOrDefault(x =>
            string.Equals(x.Key, currency, StringComparison.OrdinalIgnoreCase)).Value;
        if (rate is null || !double.IsFinite(rate.UnitRate) || rate.UnitRate <= 0d)
        {
            unitRate = 0d;
            return false;
        }

        unitRate = rate.UnitRate;
        return true;
    }

    internal static bool TryGetCurrencyConversionFactor(
        string sourceCurrency,
        string settlementCurrency,
        IReadOnlyDictionary<string, CurrencyRateEntity> rates,
        out double factor)
    {
        if (!TryGetRubRate(sourceCurrency, rates, out var sourceRubRate) ||
            !TryGetRubRate(settlementCurrency, rates, out var settlementRubRate))
        {
            factor = 0d;
            return false;
        }

        factor = sourceRubRate / settlementRubRate;
        return double.IsFinite(factor) && factor > 0d;
    }

    private static bool TryGetRubRate(
        string currency,
        IReadOnlyDictionary<string, CurrencyRateEntity> rates,
        out double rubRate)
    {
        if (NormalizeCurrency(currency) == "RUB")
        {
            rubRate = 1d;
            return true;
        }

        var rate = rates.FirstOrDefault(x =>
            NormalizeCurrency(x.Key) == NormalizeCurrency(currency)).Value;
        if (rate is null || !double.IsFinite(rate.UnitRate) || rate.UnitRate <= 0d)
        {
            rubRate = 0d;
            return false;
        }

        rubRate = rate.UnitRate;
        return true;
    }

    private static string NormalizeCurrency(string currency) =>
        currency.Trim().ToUpperInvariant() switch
        {
            "SUR" or "RUR" => "RUB",
            var normalized => normalized
        };
}
