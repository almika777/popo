using Popo.MarketData.Contracts.Iss;
using Popo.Portfolio;

namespace Popo.Api.Validators;

public sealed record DefaultOpenPositionInput(
    IReadOnlyList<PortfolioTradeRecord> Trades,
    MoexMarketdata Marketdata,
    MoexBond Security);
