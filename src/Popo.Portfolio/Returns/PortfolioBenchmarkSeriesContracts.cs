namespace Popo.Portfolio.Returns;

internal sealed record BenchmarkSeriesCalculation(
    double ProfitPercent,
    IReadOnlyList<PortfolioBenchmarkPoint> Points);

internal sealed record LqdtBenchmarkSeriesCalculation(
    DateOnly StartPriceDate,
    DateOnly EndPriceDate,
    BenchmarkSeriesCalculation Series);

internal sealed record MoneyMarketFundBenchmarkSeriesCalculation(
    DateOnly StartPriceDate,
    DateOnly EndPriceDate,
    BenchmarkSeriesCalculation Series);

internal sealed record IndexedBondBenchmarkSeriesCalculation(
    DateOnly? ComparisonStartDate,
    DateOnly? StartObservationDate,
    DateOnly? EndObservationDate,
    BenchmarkSeriesCalculation? Series,
    string? UnavailableReason);
