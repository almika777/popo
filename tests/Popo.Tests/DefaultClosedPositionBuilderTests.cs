using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio;
using Popo.Portfolio.ClosedSessions;

namespace Popo.Tests;

[TestFixture]
public sealed class DefaultClosedPositionBuilderTests
{
    [TestCaseSource(nameof(ClosedPositionCases))]
    public void Calculate_BuildsClosedPositionFromTrades(
        ClosedSessionInstrument instrument, DateTimeOffset calculatedAt, ClosedPositionSession[] expected)
    {
        var results = new ClosedPositionSessionCalculator().Calculate(instrument, calculatedAt);

        Assert.That(results, Is.EqualTo(expected));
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
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000001", "TQCB", "RUB", "Test bond", startDate, endDate, 5,
                2, 2000, 2200, 4, 0, 200, 22, 218, 10.9, 794.91, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected }).SetName("Calculate_CompleteFixedCouponSession");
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
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000002", "TQCB", "RUB", "Partial sale bond", startDate, endDate, 50,
                10, 10000, 11000, 20, 0, 1000, 380, 1360, 13.6, 130.5, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected }).SetName("Calculate_PartialSaleAccruesCouponOnRemainingQuantity");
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
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000003", "TQCB", "RUB", "Additional purchase bond", startDate, endDate, 30,
                15, 15500, 18000, 30, 0, 2500, 400, 2870, 18.52, 255.25, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected }).SetName("Calculate_AdditionalPurchaseAccruesCouponOnIncreasedQuantity");
        }
        {
            // Покупка 10 бумаг на 20 дней; два известных купона дают 1 и 2 руб. в день.
            // Купон: 10 × 10 × 1 + 10 × 10 × 2 = 300; тело: 10500 − 10000 = 500.
            // Итог: 500 + 300 − 20 комиссии = 780; доходность 7,8%, годовая оценка 142,21%.
            var couponStartDate = new DateOnly(2026, 1, 1);
            var startDate = new DateOnly(2026, 1, 21);
            var nextCouponStartDate = new DateOnly(2026, 1, 31);
            var endDate = new DateOnly(2026, 2, 10);
            var nextCouponEndDate = new DateOnly(2026, 3, 2);
            var sessionId = Guid.Parse("40000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 11, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("40000000-0000-0000-0000-000000000002"), endDate,
                    TradeSide.Sell, 10, 1050, 10)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000004", "TQCB", "RUB", "Changing coupon bond", "RUB", "Фикс с известным купоном", "",
                12, 1000, null, trades,
                [new(couponStartDate, nextCouponStartDate, 30, null, "RUB"),
                 new(nextCouponStartDate, nextCouponEndDate, 60, null, "RUB")], [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000004", "TQCB", "RUB", "Changing coupon bond", startDate, endDate, 20,
                10, 10000, 10500, 20, 0, 500, 300, 780, 7.8, 142.21, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected }).SetName("Calculate_UsesEachKnownCouponPeriod");
        }

        {
            // Покупка 10 бумаг по 1000 руб. и продажа через 10 дней по 900 руб.
            // Купон: 10 × 10 × 1 = 100; тело: 9000 − 10000 = −1000.
            // Итог: −1000 + 100 − 20 комиссии = −920; доходность −9,2%, годовая оценка −335,46%.
            var startDate = new DateOnly(2026, 3, 1);
            var endDate = new DateOnly(2026, 3, 11);
            var couponEndDate = new DateOnly(2026, 3, 31);
            var sessionId = Guid.Parse("50000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 3, 12, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("50000000-0000-0000-0000-000000000002"), endDate,
                    TradeSide.Sell, 10, 900, 10)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000005", "TQCB", "RUB", "Loss bond", "RUB", "Фикс с известным купоном", "",
                12, 1000, null, trades, [new(startDate, couponEndDate, 30, null, "RUB")], [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000005", "TQCB", "RUB", "Loss bond", startDate, endDate, 10,
                10, 10000, 9000, 20, 0, -1000, 100, -920, -9.2, -335.46, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected }).SetName("Calculate_AccountsForLossAndBothCommissions");
        }

        {
            // Покупка и продажа 2 бумаг в один день: дней владения и купонного дохода нет.
            // Тело: 2100 − 2000 = 100; итог: 100 − 4 комиссии = 96, или 4,8%.
            // Капитал-дни равны нулю, годовая оценка отсутствует.
            var tradeDate = new DateOnly(2026, 4, 10);
            var couponStartDate = new DateOnly(2026, 4, 1);
            var couponEndDate = new DateOnly(2026, 5, 1);
            var sessionId = Guid.Parse("60000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 4, 11, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, tradeDate, TradeSide.Buy, 2, 1000, 2),
                new(Guid.Parse("60000000-0000-0000-0000-000000000002"), tradeDate,
                    TradeSide.Sell, 2, 1050, 2)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000006", "TQCB", "RUB", "Same day bond", "RUB", "Фикс с известным купоном", "",
                12, 1000, null, trades, [new(couponStartDate, couponEndDate, 30, null, "RUB")], [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000006", "TQCB", "RUB", "Same day bond", tradeDate, tradeDate, 0,
                2, 2000, 2100, 4, 0, 100, 0, 96, 4.8, null, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected }).SetName("Calculate_SameDayTradeHasNoCouponOrAnnualizedReturn");
        }
        {
            // 10 бумаг по 1000 руб., НКД покупки 100 руб. на бумагу; затем продажа 4 и 6 бумаг.
            // Тело 1000, купон 380, комиссии 20, итог 1360, доходность 13.6%.
            // Капитал-дни: (10000 + 1000 НКД + 10 комиссии) × 20 + 6606 × 30 = 418380.
            // Годовая оценка 118.65%; НКД сделок в денежный итог не входит.
            var startDate = new DateOnly(2026, 6, 1);
            var partialSaleDate = new DateOnly(2026, 6, 21);
            var secondCouponStartDate = new DateOnly(2026, 7, 1);
            var endDate = new DateOnly(2026, 7, 21);
            var secondCouponEndDate = new DateOnly(2026, 7, 31);
            var sessionId = Guid.Parse("81000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 7, 22, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10, 100),
                new(Guid.Parse("81000000-0000-0000-0000-000000000002"), partialSaleDate,
                    TradeSide.Sell, 4, 1100, 4),
                new(Guid.Parse("81000000-0000-0000-0000-000000000003"), endDate,
                    TradeSide.Sell, 6, 1100, 6)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000081", "TQCB", "RUB", "Accrued interest bond", "RUB", "Фикс с известным купоном", "", 12, 1000, null,
                trades, [new(startDate, secondCouponStartDate, 30, null, "RUB"),
                         new(secondCouponStartDate, secondCouponEndDate, 30, null, "RUB")], [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A000081", "TQCB", "RUB", "Accrued interest bond", startDate, endDate, 50,
                10, 10000, 11000, 20, 0, 1000, 380, 1360, 13.6, 118.65, true, null, "Default", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_PurchaseAccruedInterestIncludedInCapitalDaysAfterPartialSale");
        }
        {
            // Продали весь остаток и в тот же день открыли новую позицию; затем закрыли и её.
            // Первая сессия: тело 200, купон 20, комиссии 4, итог 216, годовых 358,04%.
            // Вторая сессия: тело 100, купон 10, комиссии 2, итог 108, годовых 437,51%.
            var startDate = new DateOnly(2026, 8, 1);
            var reopenDate = new DateOnly(2026, 8, 11);
            var endDate = new DateOnly(2026, 8, 21);
            var couponEndDate = new DateOnly(2026, 8, 31);
            var firstSessionId = Guid.Parse("91000000-0000-0000-0000-000000000001");
            var secondSessionId = Guid.Parse("91000000-0000-0000-0000-000000000003");
            var calculatedAt = new DateTimeOffset(2026, 8, 22, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(firstSessionId, startDate, TradeSide.Buy, 2, 1000, 2, 100),
                new(Guid.Parse("91000000-0000-0000-0000-000000000002"), reopenDate, TradeSide.Sell, 2, 1100, 2),
                new(secondSessionId, reopenDate, TradeSide.Buy, 1, 900, 1),
                new(Guid.Parse("91000000-0000-0000-0000-000000000004"), endDate, TradeSide.Sell, 1, 1000, 1)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A000091", "TQCB", "RUB", "Same-day reopening bond", "RUB", "Фикс с известным купоном", "", 12, 1000, null,
                trades, [new(startDate, couponEndDate, 30, null, "RUB")], [], []);
            var expected = new ClosedPositionSession[]
            {
                new(firstSessionId, "RU000A000091", "TQCB", "RUB", "Same-day reopening bond", startDate, reopenDate, 10,
                    2, 2000, 2200, 4, 0, 200, 20, 216, 10.8, 358.04, true, null, "Default", calculatedAt),
                new(secondSessionId, "RU000A000091", "TQCB", "RUB", "Same-day reopening bond", reopenDate, endDate, 10,
                    1, 900, 1000, 2, 0, 100, 10, 108, 12, 437.51, true, null, "Default", calculatedAt)
            };

            yield return new TestCaseData(instrument, calculatedAt, expected).SetName("Calculate_ReopenedOnClosingDayCreatesSeparateSessions");
        }
        {
            // Продали весь остаток, через 5 дней открыли новую позицию и потом закрыли её.
            // Первая сессия: тело 200, купон 20, комиссии 4, итог 216, годовых 358,04%.
            // Вторая сессия: тело 100, купон 10, комиссии 2, итог 108, годовых 437,51%.
            var startDate = new DateOnly(2026, 9, 1);
            var closeDate = new DateOnly(2026, 9, 11);
            var reopenDate = new DateOnly(2026, 9, 16);
            var endDate = new DateOnly(2026, 9, 26);
            var couponEndDate = new DateOnly(2026, 10, 1);
            var firstSessionId = Guid.Parse("a1000000-0000-0000-0000-000000000001");
            var secondSessionId = Guid.Parse("a1000000-0000-0000-0000-000000000003");
            var calculatedAt = new DateTimeOffset(2026, 9, 27, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(firstSessionId, startDate, TradeSide.Buy, 2, 1000, 2, 100),
                new(Guid.Parse("a1000000-0000-0000-0000-000000000002"), closeDate, TradeSide.Sell, 2, 1100, 2),
                new(secondSessionId, reopenDate, TradeSide.Buy, 1, 900, 1),
                new(Guid.Parse("a1000000-0000-0000-0000-000000000004"), endDate, TradeSide.Sell, 1, 1000, 1)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000A1", "TQCB", "RUB", "Later reopening bond", "RUB", "Фикс с известным купоном", "", 12, 1000, null,
                trades, [new(startDate, couponEndDate, 30, null, "RUB")], [], []);
            var expected = new ClosedPositionSession[]
            {
                new(firstSessionId, "RU000A0000A1", "TQCB", "RUB", "Later reopening bond", startDate, closeDate, 10,
                    2, 2000, 2200, 4, 0, 200, 20, 216, 10.8, 358.04, true, null, "Default", calculatedAt),
                new(secondSessionId, "RU000A0000A1", "TQCB", "RUB", "Later reopening bond", reopenDate, endDate, 10,
                    1, 900, 1000, 2, 0, 100, 10, 108, 12, 437.51, true, null, "Default", calculatedAt)
            };

            yield return new TestCaseData(instrument, calculatedAt, expected).SetName("Calculate_ReopenedOnLaterDayCreatesSeparateSessions");
        }

        {
            // Дата фиксации не влияет на расчёт обычной бумаги: одинаковые купоны остаются одним периодом.
            var startDate = new DateOnly(2026, 1, 1);
            var endDate = new DateOnly(2026, 1, 6);
            var sessionId = Guid.Parse("c1000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 2, 1_000, 2),
                new(Guid.Parse("c1000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 2, 1_100, 2)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(startDate, startDate.AddDays(10), 22, null, "RUB", null),
                new(startDate, startDate.AddDays(10), 22, null, "RUB", startDate.AddDays(8))
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000D1", "TQCB", "RUB", "Duplicate coupon bond", "RUB", "Фикс с известным купоном", "",
                2, 1_000, null, trades, coupons, [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000D1", "TQCB", "RUB", "Duplicate coupon bond", startDate, endDate, 5,
                2, 2_000, 2_200, 4, 0, 200, 22, 218, 10.9, 794.91, true, null, "Default", calculatedAt);
            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_IgnoresRecordDateWhenDeduplicatingCoupons");
        }
    }
}