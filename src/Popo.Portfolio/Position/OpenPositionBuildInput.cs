using Popo.MarketData;
using Popo.MarketData.Contracts.Iss;
using Popo.Portfolio;
using Popo.Portfolio.Position;

namespace Popo.Portfolio.Position;

public sealed record OpenPositionBuildInput
{
    public required IReadOnlyList<PortfolioTradeRecord> Trades { get; init; }
    public required MoexMarketdata Marketdata { get; init; }
    public required MoexBond Security { get; init; }
    public required DateOnly AsOf { get; init; }
    public IReadOnlyList<OpenPositionCoupon> Coupons { get; init; } = [];
    public IReadOnlyList<BondAmortizationReference> Amortizations { get; init; } = [];
    public CurrencyRateRecord? CurrentCurrencyRate { get; init; }
    public IReadOnlyList<CurrencyRateRecord> CurrencyRates { get; init; } = [];
}
