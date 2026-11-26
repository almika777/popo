namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class FloaterClosedPositionBuilder : DefaultClosedPositionBuilder
{
    public override string Kind => "Floater";

    /// <summary>При отсутствии суммы купона использует последнюю известную сумму предыдущего периода.</summary>
    protected override (ClosedSessionCoupon Period, string? IncompleteReason) SelectCouponPeriod(
        ClosedSessionCoupon period, IReadOnlyList<ClosedSessionCoupon> periods, DateOnly date)
    {
        if (HasCouponAmount(period))
            return (period, null);

        var earlierCoupons = periods
            .Where(previous => previous.EndDate <= period.StartDate && HasCouponAmount(previous))
            .OrderByDescending(previous => previous.EndDate)
            .ToArray();
        if (earlierCoupons.Length == 0)
            return (period, null);

        var latestEndDate = earlierCoupons[0].EndDate;
        var latestCoupons = earlierCoupons.Where(previous => previous.EndDate == latestEndDate).ToArray();
        return latestCoupons.Length == 1
            ? (latestCoupons[0], null)
            : (period, $"Купонный график отсутствует или неоднозначен на {date:yyyy-MM-dd}.");
    }

    private static bool HasCouponAmount(ClosedSessionCoupon period)
        => period.Value is >= 0 || period.ValueInRub is >= 0;
}
