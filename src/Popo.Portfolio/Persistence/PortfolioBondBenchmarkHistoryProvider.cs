using Popo.MarketData;
using Popo.Portfolio.Returns;

namespace Popo.Portfolio.Persistence;

public sealed class PortfolioBondBenchmarkHistoryProvider(IBondBenchmarkHistoryProvider history)
    : IPortfolioBondBenchmarkHistoryProvider
{
    /// <inheritdoc />
    public async Task<PortfolioBondBenchmarkHistory?> GetHistoryAsync(
        string secId, string boardId, DateOnly from, DateOnly through, CancellationToken cancellationToken)
    {
        var result = await history.GetHistoryAsync(secId, boardId, from, through, cancellationToken);
        return result is null ? null : new PortfolioBondBenchmarkHistory(
            result.SecId, result.BoardId, result.FaceUnit, result.CurrencyId,
            result.Points.Select(point => new PortfolioBondBenchmarkPricePoint(point.Date,
                point.ClosePricePercent, point.LegalClosePricePercent, point.FaceValue,
                point.CouponPercent, point.AccruedInterest)).ToArray(),
            result.CouponPeriods.Select(coupon => new PortfolioBondBenchmarkCouponPeriod(
                coupon.PeriodStartDate, coupon.CouponDate, coupon.RecordDate, coupon.AmountInRub)).ToArray());
    }
}

