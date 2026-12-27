using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio;
using Popo.Portfolio.ClosedSessions;

namespace Popo.Tests;

[TestFixture]
public sealed class AmortizingClosedPositionBuilderTests
{
    [TestCaseSource(nameof(ClosedPositionCases))]
    public void Calculate_BuildsClosedPositionFromTrades(
        ClosedSessionInstrument instrument, DateTimeOffset calculatedAt, ClosedPositionSession[] expected)
    {
        var result = new ClosedPositionSessionCalculator().Calculate(instrument, calculatedAt);

        Assert.That(result, Is.EqualTo(expected));
    }

    private static IEnumerable<TestCaseData> ClosedPositionCases()
    {
        {
            // Покупка 10 бумаг по 1000, через 30 дней амортизация 100 на бумагу,
            // ещё через 30 дней продажа 10 по 900. Комиссия каждой сделки — 10.
            // Купон: 10 × 30 + 10 × 27 = 570; амортизация: 10 × 100 = 1000.
            // Тело: 9000 + 1000 − 10000 = 0; итог: 0 + 570 − 20 = 550, или 5,5%.
            // Капитал-дни: 10010 × 30 + 9010 × 30 = 570600; годовая оценка: 35,18%.
            var startDate = new DateOnly(2026, 1, 1);
            var amortizationDate = new DateOnly(2026, 1, 31);
            var endDate = new DateOnly(2026, 3, 2);
            var maturityDate = new DateOnly(2026, 12, 31);
            var sessionId = Guid.Parse("b1000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 3, 3, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("b1000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 10, 900, 10)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000B1", "TQCB", "RUB", "Amortizing bond", "RUB", "Амортизируемая облигация", "",
                12, 1000, maturityDate, trades,
                [new(startDate, amortizationDate, 30, null, "RUB"),
                 new(amortizationDate, endDate, 27, null, "RUB")],
                [new(amortizationDate, 100, null, null, 1000, "RUB")], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000B1", "TQCB", "RUB", "Amortizing bond", startDate, endDate, 60,
                10, 10000, 9000, 20, 1000, 0, 570, 550, 5.5, 35.18, true, null, "Amortizing", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_OneAmortizationAndFullSale");
        }
        {
            // Продали 4 из 10 бумаг до амортизации; выплата 100 приходится на оставшиеся 6.
            // Купон: 10 × 20 + 6 × 10 + 6 × 27 = 422; тело: 9800 + 600 − 10000 = 400.
            // Итого: 400 + 422 − 20 = 802, или 8,02%; капитал-дни 422440; годовых 69,30%.
            var startDate = new DateOnly(2026, 4, 1);
            var partialSaleDate = new DateOnly(2026, 4, 21);
            var amortizationDate = new DateOnly(2026, 5, 1);
            var endDate = new DateOnly(2026, 5, 31);
            var maturityDate = new DateOnly(2026, 12, 31);
            var sessionId = Guid.Parse("c1000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 6, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("c1000000-0000-0000-0000-000000000002"), partialSaleDate, TradeSide.Sell, 4, 1100, 4),
                new(Guid.Parse("c1000000-0000-0000-0000-000000000003"), endDate, TradeSide.Sell, 6, 900, 6)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C1", "TQCB", "RUB", "Partial sale before amortization", "RUB", "Амортизируемая облигация", "",
                12, 1000, maturityDate, trades,
                [new(startDate, amortizationDate, 30, null, "RUB"),
                 new(amortizationDate, endDate, 27, null, "RUB")],
                [new(amortizationDate, 100, null, null, 1000, "RUB")], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C1", "TQCB", "RUB", "Partial sale before amortization", startDate, endDate, 60,
                10, 10000, 9800, 20, 600, 400, 422, 802, 8.02, 69.30, true, null, "Amortizing", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_PartialSaleBeforeAmortization");
        }

        {
            // В день выплаты продали 4 и купили 2: амортизация 100 начисляется на 6 прежних бумаг.
            // Купон: 10 × 10 + 8 × 20 = 260; тело: 11200 + 600 − 12000 = −200.
            // Итого 60, или 0,5%; капитал-дни 10000 × 10 + 7400 × 20 = 248000; годовых 8,83%.
            var startDate = new DateOnly(2026, 6, 1);
            var amortizationDate = new DateOnly(2026, 6, 11);
            var endDate = new DateOnly(2026, 7, 1);
            var maturityDate = new DateOnly(2026, 12, 31);
            var sessionId = Guid.Parse("d1000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 7, 2, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 0),
                new(Guid.Parse("d1000000-0000-0000-0000-000000000002"), amortizationDate, TradeSide.Sell, 4, 1000, 0),
                new(Guid.Parse("d1000000-0000-0000-0000-000000000003"), amortizationDate, TradeSide.Buy, 2, 1000, 0),
                new(Guid.Parse("d1000000-0000-0000-0000-000000000004"), endDate, TradeSide.Sell, 8, 900, 0)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000D1", "TQCB", "RUB", "Same-day amortization trades", "RUB", "Амортизируемая облигация", "",
                12, 1000, maturityDate, trades,
                [new(startDate, endDate, 30, null, "RUB")],
                [new(amortizationDate, 100, null, null, 1000, "RUB")], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000D1", "TQCB", "RUB", "Same-day amortization trades", startDate, endDate, 30,
                12, 12000, 11200, 0, 600, -200, 260, 60, 0.5, 8.83, true, null, "Amortizing", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_SaleAndPurchaseOnAmortizationDay");
        }

        {
            // НКД покупки 100 на бумагу входит в капитал-дни, но не в итоговый денежный результат.
            // Купон 570, тело 0, комиссии 20, итог 550, или 5,5%.
            // Капитал-дни: 11010 × 30 + 10010 × 30 = 630600; годовых 31,83%.
            var startDate = new DateOnly(2026, 7, 1);
            var amortizationDate = new DateOnly(2026, 7, 31);
            var endDate = new DateOnly(2026, 8, 30);
            var maturityDate = new DateOnly(2026, 12, 31);
            var sessionId = Guid.Parse("e1000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 8, 31, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 1000, 10, 100),
                new(Guid.Parse("e1000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 10, 900, 10)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000E1", "TQCB", "RUB", "Purchase accrued interest", "RUB", "Амортизируемая облигация", "",
                12, 1000, maturityDate, trades,
                [new(startDate, amortizationDate, 30, null, "RUB"),
                 new(amortizationDate, endDate, 27, null, "RUB")],
                [new(amortizationDate, 100, null, null, 1000, "RUB")], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000E1", "TQCB", "RUB", "Purchase accrued interest", startDate, endDate, 60,
                10, 10000, 9000, 20, 1000, 0, 570, 550, 5.5, 31.83, true, null, "Amortizing", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_PurchaseAccruedInterestIncludedInCapitalDays");
        }
        {
            // Сумма частичной выплаты неизвестна: купон считается, тело и итог недоступны.
            var startDate = new DateOnly(2026, 9, 1);
            var amortizationDate = new DateOnly(2026, 9, 11);
            var endDate = new DateOnly(2026, 9, 21);
            var maturityDate = new DateOnly(2026, 12, 31);
            var sessionId = Guid.Parse("f1000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 9, 22, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 2, 1000, 0),
                new(Guid.Parse("f1000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 2, 1000, 0)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000F1", "TQCB", "RUB", "Unknown amortization", "RUB", "Амортизируемая облигация", "",
                12, 1000, maturityDate, trades, [new(startDate, endDate, 20, null, "RUB")],
                [new(amortizationDate, null, null, null, 1000, "RUB")], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000F1", "TQCB", "RUB", "Unknown amortization", startDate, endDate, 20,
                2, 2000, 2000, 0, null, null, 40, null, null, null, false,
                "Недостаточно данных для отделения частичной амортизации от погашения на 2026-09-11.",
                "Amortizing", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_UnknownAmortizationLeavesResultIncomplete");
        }

        {
            // До покупки погашено 900 из 1000; финальные 100 учтены продажей и не добавляются ещё раз.
            // Купон 20; тело 100 − 100 = 0; итог 20, или 20%; капитал-дни 100 × 20, годовых 365%.
            var earlierAmortDate = new DateOnly(2026, 9, 21);
            var startDate = new DateOnly(2026, 10, 1);
            var redemptionDate = new DateOnly(2026, 10, 11);
            var endDate = new DateOnly(2026, 10, 21);
            var sessionId = Guid.Parse("a2000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 10, 22, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100, 0),
                new(Guid.Parse("a2000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 100, 0)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000A2", "TQCB", "RUB", "Final redemption", "RUB", "Амортизируемая облигация", "",
                12, 1000, null, trades, [new(startDate, endDate, 20, null, "RUB")],
                [new(earlierAmortDate, 900, null, null, 1000, "RUB"),
                 new(redemptionDate, 100, null, null, 1000, "RUB")], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000A2", "TQCB", "RUB", "Final redemption", startDate, endDate, 20,
                1, 100, 100, 0, 0, 0, 20, 20, 20, 365, true, null, "Amortizing", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_ExcludesFinalRedemptionEnteredAsSale");
        }
    }
}
