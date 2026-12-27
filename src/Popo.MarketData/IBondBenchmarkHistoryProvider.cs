namespace Popo.MarketData;

public sealed record BondBenchmarkPricePoint(
    DateOnly Date, double? ClosePricePercent, double? LegalClosePricePercent,
    double FaceValue, double CouponPercent, double? AccruedInterest);

public sealed record BondBenchmarkCouponPeriod(
    DateOnly PeriodStartDate, DateOnly CouponDate, DateOnly? RecordDate, double? AmountInRub);

public sealed record BondBenchmarkHistory(
    string SecId, string BoardId, string FaceUnit, string CurrencyId,
    IReadOnlyList<BondBenchmarkPricePoint> Points, IReadOnlyList<BondBenchmarkCouponPeriod> CouponPeriods);

public interface IBondBenchmarkHistoryProvider
{
    Task<BondBenchmarkHistory?> GetHistoryAsync(
        string secId, string boardId, DateOnly from, DateOnly through, CancellationToken cancellationToken);
}
