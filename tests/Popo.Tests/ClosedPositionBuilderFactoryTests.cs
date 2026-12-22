using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio;
using Popo.Portfolio.ClosedSessions;

namespace Popo.Tests;

[TestFixture]
public sealed class ClosedPositionBuilderFactoryTests
{
    [TestCaseSource(nameof(BuilderCases))]
    public void Create_SelectsBuilderByBondTypeAndReturnsExpectedAvailability(
        string bondType, Type expectedType, string expectedKind, bool available)
    {
        var startDate = new DateOnly(2026, 1, 1);
        var endDate = new DateOnly(2026, 1, 11);
        var sessionId = Guid.NewGuid();
        var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
        var trades = new ClosedSessionTrade[]
        {
            new(sessionId, startDate, TradeSide.Buy, 1, 1000, 0),
            new(Guid.NewGuid(), endDate, TradeSide.Sell, 1, 1100, 0)
        };
        var instrument = new ClosedSessionInstrument(
            "FACTORY-BOND", "TQCB", "RUB", "Factory bond", "RUB", bondType, "", 12, 1000, null,
            trades, [new(startDate, startDate.AddDays(30), 30, null, "RUB", startDate.AddDays(25))], [], []);
        var input = new ClosedPositionBuildInput(
            instrument, sessionId, startDate, endDate, 1, 1000, 1100, 0,
            [new(startDate, endDate, 1)], calculatedAt);

        var builder = new ClosedPositionBuilderFactory().Create(instrument);
        var result = builder.Build(input);

        Assert.Multiple(() =>
        {
            Assert.That(builder, Is.TypeOf(expectedType));
            Assert.That(result.CalculatorKind, Is.EqualTo(expectedKind));
            Assert.That(result.IsComplete, Is.EqualTo(available));
            if (available)
            {
                Assert.That(result.CouponIncome, Is.EqualTo(expectedKind == "Currency" ? 0 : 10));
                Assert.That(result.TotalPnl, Is.EqualTo(expectedKind == "Currency" ? 100 : 110));
                Assert.That(result.IncompleteReason, Is.Null);
            }
            else
            {
                Assert.That(result.CouponIncome, Is.Null);
                Assert.That(result.AmortizationIncome, Is.Null);
                Assert.That(result.BodyPnl, Is.Null);
                Assert.That(result.TotalPnl, Is.Null);
                Assert.That(result.TotalPnlPercent, Is.Null);
                Assert.That(result.AnnualizedPnlPercent, Is.Null);
                Assert.That(result.IncompleteReason, Is.Not.Null.And.Not.Empty);
            }
        });
    }

    private static IEnumerable<TestCaseData> BuilderCases()
    {
        yield return new TestCaseData("Облигация с фиксированным (известным) купоном", typeof(DefaultClosedPositionBuilder), "Default", true)
            .SetName("Factory_FixedCouponBond");
        yield return new TestCaseData("Фикс с известным купоном", typeof(DefaultClosedPositionBuilder), "Default", true)
            .SetName("Factory_FixedCouponShortName");
        yield return new TestCaseData("Флоатер", typeof(FloaterClosedPositionBuilder), "Floater", true)
            .SetName("Factory_Floater");
        yield return new TestCaseData("Облигация с плавающим купоном", typeof(FloaterClosedPositionBuilder), "Floater", true)
            .SetName("Factory_FloatingCouponBond");
        yield return new TestCaseData("Валютная облигация", typeof(CurrencyClosedPositionBuilder), "Currency", true)
            .SetName("Factory_CurrencyBond");
        yield return new TestCaseData("Валютные облигации", typeof(CurrencyClosedPositionBuilder), "Currency", true)
            .SetName("Factory_CurrencyBonds");
        yield return new TestCaseData("Амортизируемая облигация", typeof(AmortizingClosedPositionBuilder), "Amortizing", true)
            .SetName("Factory_AmortizingBond");
        yield return new TestCaseData("Неизвестный тип", typeof(DefaultClosedPositionBuilder), "Default", true)
            .SetName("Factory_UnknownTypeUsesDefault");
        yield return new TestCaseData("", typeof(DefaultClosedPositionBuilder), "Default", true)
            .SetName("Factory_EmptyTypeUsesDefault");
    }
}
