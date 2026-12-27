namespace Popo.MarketData.Statistics;

public interface IBondDailyPriceComparisonCalculator
{
    Task<BondDailyPriceComparison?> CalculateAsync(DateOnly date, CancellationToken cancellationToken);
}
