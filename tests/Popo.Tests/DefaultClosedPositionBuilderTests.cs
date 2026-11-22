using NUnit.Framework;
using Popo.Core.Portfolio;
using Popo.Core.Portfolio.ClosedSessions;

namespace Popo.Tests;

[TestFixture]
public sealed class DefaultClosedPositionBuilderTests
{
    [TestCaseSource(nameof(ClosedPositionCases))]
    public void Build_CalculatesClosedPosition(ClosedPositionBuildInput input, ClosedPositionSession expected)
    {
        var result = new DefaultClosedPositionBuilder().Build(input);

        Assert.That(result, Is.EqualTo(expected));
    }

    private static IEnumerable<TestCaseData> ClosedPositionCases()
    {
        {
            // Покупка и полная продажа 2 бумаг через 5 дней; купон 22 руб. за 10 дней.
            // Купон: 2 × 5 × 22 / 10 = 22; тело: 2200 − 2000 = 200.
            // Итог: 200 + 22 − 4 комиссии = 218; доходность 10,9%, годовая оценка 794,91%.
            var startDate = new DateOnly(2026, 1, 1);
            var endDate = new DateOnly(2026, 1, 6);
            var sessionId = Guid.Parse("10000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 2, 1000, 2),
                new(Guid.Parse("10000000-0000-0000-0000-000000000002"), endDate,
                    TradeSide.Sell, 2, 1100, 2)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000001", "TQCB", "RUB", "Test bond", "RUB", "Фикс с известным купоном", "",
                2, 1000, null, trades,
                [new(startDate, startDate.AddDays(10), 22, null, "RUB")], [], []);
            var input = new ClosedPositionBuildInput(
                instrument, sessionId, startDate, endDate,
                2, 2000, 2200, 4, 10010, [new(startDate, endDate, 2)], calculatedAt);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000001", "TQCB", "RUB", "Test bond", startDate, endDate, 5,
                2, 2000, 2200, 4, 0, 200, 22, 218, 10.9, 794.91, true, null, "Default", calculatedAt);

            yield return new TestCaseData(input, expected).SetName("Build_CompleteFixedCouponSession");
        }

        {
            // Покупка 10 бумаг, через 20 дней продажа 4, ещё через 30 дней продажа оставшихся 6.
            // Купон: 10 × 20 × 1 + 6 × 30 × 1 = 380; тело: 11000 − 10000 = 1000.
            // Итог: 1000 + 380 − 20 комиссии = 1360; доходность 13,6%, годовая оценка 130,5%.
            var startDate = new DateOnly(2026, 1, 1);
            var partialSaleDate = new DateOnly(2026, 1, 21);
            var secondCouponStartDate = new DateOnly(2026, 1, 31);
            var endDate = new DateOnly(2026, 2, 20);
            var secondCouponEndDate = new DateOnly(2026, 3, 2);
            var sessionId = Guid.Parse("20000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 21, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("20000000-0000-0000-0000-000000000002"), partialSaleDate,
                    TradeSide.Sell, 4, 1100, 4),
                new(Guid.Parse("20000000-0000-0000-0000-000000000003"), endDate,
                    TradeSide.Sell, 6, 1100, 6)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000002", "TQCB", "RUB", "Partial sale bond", "RUB", "Фикс с известным купоном", "",
                12, 1000, null, trades,
                [new(startDate, secondCouponStartDate, 30, null, "RUB"),
                 new(secondCouponStartDate, secondCouponEndDate, 30, null, "RUB")], [], []);
            var input = new ClosedPositionBuildInput(
                instrument, sessionId, startDate, endDate, 10, 10000, 11000, 20, 380380,
                [new(startDate, partialSaleDate, 10), new(partialSaleDate, endDate, 6)], calculatedAt);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000002", "TQCB", "RUB", "Partial sale bond", startDate, endDate, 50,
                10, 10000, 11000, 20, 0, 1000, 380, 1360, 13.6, 130.5, true, null, "Default", calculatedAt);

            yield return new TestCaseData(input, expected).SetName("Build_PartialSaleAccruesCouponOnRemainingQuantity");
        }
        {
            // Покупка 10 бумаг, через 10 дней докупка 5, ещё через 20 дней продажа всех 15.
            // Купон: 10 × 10 × 1 + 15 × 20 × 1 = 400; тело: 18000 − 15500 = 2500.
            // Итог: 2500 + 400 − 30 комиссии = 2870; доходность 18,52%, годовая оценка 255,25%.
            var startDate = new DateOnly(2026, 1, 1);
            var additionalPurchaseDate = new DateOnly(2026, 1, 11);
            var endDate = new DateOnly(2026, 1, 31);
            var sessionId = Guid.Parse("30000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("30000000-0000-0000-0000-000000000002"), additionalPurchaseDate,
                    TradeSide.Buy, 5, 1100, 5),
                new(Guid.Parse("30000000-0000-0000-0000-000000000003"), endDate,
                    TradeSide.Sell, 15, 1200, 15)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000003", "TQCB", "RUB", "Additional purchase bond", "RUB", "Фикс с известным купоном", "",
                12, 1000, null, trades, [new(startDate, endDate, 30, null, "RUB")], [], []);
            var input = new ClosedPositionBuildInput(
                instrument, sessionId, startDate, endDate, 15, 15500, 18000, 30, 410400,
                [new(startDate, additionalPurchaseDate, 10), new(additionalPurchaseDate, endDate, 15)], calculatedAt);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000003", "TQCB", "RUB", "Additional purchase bond", startDate, endDate, 30,
                15, 15500, 18000, 30, 0, 2500, 400, 2870, 18.52, 255.25, true, null, "Default", calculatedAt);

            yield return new TestCaseData(input, expected).SetName("Build_AdditionalPurchaseAccruesCouponOnIncreasedQuantity");
        }
    }
}