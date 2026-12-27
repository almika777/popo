using NUnit.Framework;
using Popo.Core.Enums;
using Popo.MarketData;
using Popo.MarketData.Contracts.Iss;
using Popo.Portfolio;
using Popo.Portfolio.Position;
using Popo.Portfolio.Position.Builders;

namespace Popo.Tests;

public sealed class AmortizingOpenPositionBuilderTests
{
    [Test]
    public void Build_IncludesOnlyPaymentsOnRemainingBonds()
    {
        var start = new DateOnly(2026, 1, 1);
        var input = new OpenPositionBuildInput
        {
            AsOf = start.AddDays(40),
            Security = new MoexBond { SecId = "BOND", FaceUnit = "RUB", FaceValue = 850, InitialFaceValue = 1000 },
            Marketdata = new MoexMarketdata { LCurrentPrice = 100 },
            Trades = [Trade(start, TradeSide.Buy, 10, 1000), Trade(start.AddDays(20), TradeSide.Sell, 4, 900),
                Trade(start.AddDays(21), TradeSide.Buy, 2, 900)],
            Amortizations = [new BondAmortizationReference("BOND", start.AddDays(10), 100, null, null, 1000, "RUB"),
                new BondAmortizationReference("BOND", start.AddDays(30), 50, null, null, 1000, "RUB")]
        };

        var result = new AmortizingOpenPositionBuilder().Build(input);

        Assert.Multiple(() =>
        {
            Assert.That(result.Quantity, Is.EqualTo(8));
            Assert.That(result.AmortizationIncome, Is.EqualTo(1000));
            Assert.That(result.UnrealizedPnl, Is.EqualTo(0));
        });
    }

    private static PortfolioTradeRecord Trade(DateOnly date, TradeSide side, int quantity, double price)
        => new(Guid.NewGuid(), "BOND", "TQCB", "RUB", date, side, quantity, price, 1000, 0, 0, 0, quantity * price);
}
