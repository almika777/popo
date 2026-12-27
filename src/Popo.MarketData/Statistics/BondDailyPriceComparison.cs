namespace Popo.MarketData.Statistics;

public sealed record BondDailyPriceComparison(
    DateOnly ComparedWithDate,
    IReadOnlyCollection<BondDailyPricePoint> PreviousPrices,
    IReadOnlyCollection<BondDailyPricePoint> CurrentPrices);
