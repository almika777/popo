using Popo.Core.MarketData;
using Popo.Core;

namespace Popo.Recommendations;


internal static class DefaultBondYieldScheduleBuilder
{
    public static BondYieldSchedule? TryBuild(BondYieldRequest request, IReadOnlyCollection<CurrencyCouponSource> coupons)
    {
        var prepared = CashFlowProviderBuilder.PrepareRubleCoupons(request, coupons);
        if (prepared is null) return null;
        return BuildPrepared(prepared.Value.Request, prepared.Value.Coupons);
    }

    internal static BondYieldSchedule? BuildPrepared(BondYieldRequest request, IReadOnlyCollection<BondCouponSource> coupons)
    {
        const double daysInYear = 365d;
        const double tolerance = 1e-8;
        if (!BondYieldCashFlowBuilder.IsValidRequest(request) || !BondYieldCashFlowBuilder.HasExpectedCoupon(request, coupons) ||
            request.YieldDateType == BondYieldDateType.Maturity && request.RequiresExplicitRedemption)
            return null;

        var orderedCoupons = coupons.OrderBy(x => x.Date).ToArray();
        if (request.RequiresCouponSchedule && orderedCoupons.Length == 0) return null;
        var flows = new List<BondYieldCashFlow>();
        double? priorRate = null;
        var foundFuture = false;
        BondCouponSource? offerCoupon = null;
        double? offerRate = null;

        foreach (var coupon in orderedCoupons)
        {
            if (coupon.PeriodStartDate >= coupon.Date) return null;
            var coversOffer = request.YieldDateType == BondYieldDateType.Offer &&
                              coupon.PeriodStartDate < request.YieldDate && coupon.Date > request.YieldDate;
            if (coupon.Date > request.YieldDate && !coversOffer) continue;
            var face = coupon.Date <= request.SettlementDate ? coupon.FaceValue : request.SettlementFaceValue;
            if (!double.IsFinite(face) || face <= 0d) return null;
            var fraction = (coupon.Date.DayNumber - coupon.PeriodStartDate.DayNumber) / daysInYear;
            var rate = BondYieldCashFlowBuilder.ResolveAnnualRate(coupon, face, fraction, priorRate);
            if (rate is null)
            {
                if (coupon.Date > request.SettlementDate) return null;
                continue;
            }
            priorRate = rate;
            if (coversOffer) { offerCoupon = coupon; offerRate = rate; continue; }
            if (coupon.Date <= request.SettlementDate) continue;
            foundFuture = true;
            var amount = coupon.Value ?? face * rate.Value * fraction;
            if (!double.IsFinite(amount) || amount < 0d) return null;
            if (amount > tolerance)
                flows.Add(new(coupon.Date, amount, BondYieldCashFlowType.Coupon,
                    coupon.Value is null && coupon.AnnualRatePercent is null));
        }

        if (request.RequiresCouponSchedule && !foundFuture && offerCoupon is null) return null;
        if (request.YieldDateType == BondYieldDateType.Offer && !orderedCoupons.Any(x => x.Date == request.YieldDate))
        {
            if (request.RequiresCouponSchedule && (offerCoupon is null || offerRate is null)) return null;
            if (offerCoupon is not null && offerRate is not null)
            {
                var days = request.YieldDate.DayNumber - offerCoupon.PeriodStartDate.DayNumber;
                var accrued = request.SettlementFaceValue * offerRate.Value * days / daysInYear;
                if (!double.IsFinite(accrued) || accrued < 0d) return null;
                if (accrued > tolerance)
                    flows.Add(new(request.YieldDate, accrued, BondYieldCashFlowType.Coupon,
                        offerCoupon.Value is null && offerCoupon.AnnualRatePercent is null));
            }
        }

        var redemption = request.SettlementFaceValue *
                         (request.YieldDateType == BondYieldDateType.Offer ? request.OfferPricePercent!.Value / 100d : 1d);
        if (!double.IsFinite(redemption) || redemption < 0d) return null;
        if (redemption > tolerance) flows.Add(new(request.YieldDate, redemption, BondYieldCashFlowType.Redemption, false));
        var details = flows.OrderBy(x => x.Date).ThenBy(x => x.Type).ToArray();
        if (details.Length == 0) return null;
        return new BondYieldSchedule(request.YieldDate, request.YieldDateType, request.SettlementFaceValue,
            details.Select(x => new CashFlow(x.Amount, x.Date)).ToArray(), details);
    }
}
