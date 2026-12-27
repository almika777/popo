using Popo.MarketData;
using Popo.Portfolio.Position;

namespace Popo.Portfolio.Persistence;

public sealed class PortfolioCouponProvider(IBondReferenceDataProvider references)
    : IPortfolioCouponProvider
{
    public async Task<IReadOnlyList<OpenPositionCoupon>> GetCouponScheduleAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, CancellationToken cancellationToken)
    {
        var coupons = await references.GetCouponScheduleAsync(secIds, asOf, cancellationToken);
        return coupons.Select(coupon => new OpenPositionCoupon(coupon.SecId, coupon.StartDate,
            coupon.CouponDate, coupon.Value, coupon.FaceUnit, coupon.ValueInRub)).ToArray();
    }
}
