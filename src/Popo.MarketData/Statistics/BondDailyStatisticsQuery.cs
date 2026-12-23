namespace Popo.MarketData.Statistics;

public sealed record BondDailyStatisticsQuery(
    DateOnly Date,
    int MinimumTrades = 5,
    double MinimumTurnoverRub = 1_000_000,
    BondIssuerCategory? IssuerCategory = null);
