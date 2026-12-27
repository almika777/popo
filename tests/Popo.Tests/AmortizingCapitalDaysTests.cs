using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio;
using Popo.Portfolio.ClosedSessions;

namespace Popo.Tests;

[TestFixture]
public sealed class AmortizingCapitalDaysTests
{
    [TestCaseSource(nameof(CapitalDaysCases))]
    public void CalculateInvestedCapitalDays_UsesTradesAndAmortizations(ClosedPositionBuildInput input, double? expected)
    {
        var result = new AmortizingClosedPositionBuilder().CalculateInvestedCapitalDays(input);

        Assert.That(result, Is.EqualTo(expected));
    }

    private static IEnumerable<TestCaseData> CapitalDaysCases()
    {
        {
            // 10 бумаг по 1000, комиссия покупки 10. Через 30 дней выплата 100 на бумагу.
            // 10010 × 30 + 9010 × 30 = 570600 капитал-дней.
            var start = new DateOnly(2026, 1, 1);
            var amortDate = new DateOnly(2026, 1, 31);
            var end = new DateOnly(2026, 3, 2);
            var id = Guid.Parse("10000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 10, 1000, 10),
                new(Guid.Parse("10000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 10, 900, 10)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-1", "TQCB", "RUB", "Bond 1", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(amortDate, 100, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 10, 10000, 9000, 20, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 570600d).SetName("CapitalDays_OneAmortization");
        }
        {
            // В день выплаты продано 4 и куплено 2: выплата относится к 6 прежним бумагам.
            // 10000 × 10 + (6000 + 2000 − 600) × 20 = 248000.
            var start = new DateOnly(2026, 2, 1);
            var amortDate = new DateOnly(2026, 2, 11);
            var end = new DateOnly(2026, 3, 3);
            var id = Guid.Parse("20000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 10, 1000, 0),
                new(Guid.Parse("20000000-0000-0000-0000-000000000002"), amortDate, TradeSide.Sell, 4, 1000, 0),
                new(Guid.Parse("20000000-0000-0000-0000-000000000003"), amortDate, TradeSide.Buy, 2, 1000, 0),
                new(Guid.Parse("20000000-0000-0000-0000-000000000004"), end, TradeSide.Sell, 8, 900, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-2", "TQCB", "RUB", "Bond 2", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(amortDate, 100, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 12, 12000, 11200, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 248000d).SetName("CapitalDays_SameDaySaleAndPurchase");
        }
        {
            // Две выплаты и частичная продажа: 10000 × 10 + 9000 × 10 + 5400 × 5 + 5100 × 5.
            var start = new DateOnly(2026, 4, 1);
            var firstAmortDate = new DateOnly(2026, 4, 11);
            var partialSaleDate = new DateOnly(2026, 4, 21);
            var secondAmortDate = new DateOnly(2026, 4, 26);
            var end = new DateOnly(2026, 5, 1);
            var id = Guid.Parse("30000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 10, 1000, 0),
                new(Guid.Parse("30000000-0000-0000-0000-000000000002"), partialSaleDate, TradeSide.Sell, 4, 900, 0),
                new(Guid.Parse("30000000-0000-0000-0000-000000000003"), end, TradeSide.Sell, 6, 850, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-3", "TQCB", "RUB", "Bond 3", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(firstAmortDate, 100, null, null, 1000, "RUB"),
                 new(secondAmortDate, 50, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 10, 10000, 8700, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 242500d).SetName("CapitalDays_TwoAmortizationsAndPartialSale");
        }
        {
            // Без выплат учитываются НКД и комиссия покупки: (2 × (1000 + 100) + 2) × 10 = 22020.
            var start = new DateOnly(2026, 6, 1);
            var end = new DateOnly(2026, 6, 11);
            var id = Guid.Parse("40000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 2, 1000, 2, 100),
                new(Guid.Parse("40000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 2, 1100, 2)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-4", "TQCB", "RUB", "Bond 4", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [], [], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 2, 2000, 2200, 4, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 22020d).SetName("CapitalDays_PurchaseAccruedInterestAndCommission");
        }
        {
            // Сумма выплаты известна в процентах: 10% от 1000 = 100 на бумагу.
            // 10000 × 30 + 9000 × 30 = 570000 капитал-дней.
            var start = new DateOnly(2026, 7, 1);
            var amortDate = new DateOnly(2026, 7, 31);
            var end = new DateOnly(2026, 8, 30);
            var id = Guid.Parse("50000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 10, 1000, 0),
                new(Guid.Parse("50000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 10, 900, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-5", "TQCB", "RUB", "Bond 5", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(amortDate, null, null, 10, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 10, 10000, 9000, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 570000d).SetName("CapitalDays_AmortizationFromInitialNominalPercent");
        }
        {
            // Неизвестная выплата на оставшиеся бумаги делает капитал-дни недоступными.
            var start = new DateOnly(2026, 9, 1);
            var amortDate = new DateOnly(2026, 9, 11);
            var end = new DateOnly(2026, 9, 21);
            var id = Guid.Parse("60000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 2, 1000, 0),
                new(Guid.Parse("60000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 2, 900, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-6", "TQCB", "RUB", "Bond 6", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(amortDate, null, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 2, 2000, 1800, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, (double?)null).SetName("CapitalDays_UnknownAmortizationIsUnavailable");
        }
        {
            // Выплаты до покупки и после продажи не относятся к сессии: 10000 × 10 = 100000.
            var amortBefore = new DateOnly(2026, 10, 1);
            var start = new DateOnly(2026, 10, 11);
            var end = new DateOnly(2026, 10, 21);
            var amortAfter = new DateOnly(2026, 10, 26);
            var id = Guid.Parse("70000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 10, 1000, 0),
                new(Guid.Parse("70000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 10, 900, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-7", "TQCB", "RUB", "Bond 7", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(amortBefore, 100, null, null, 1000, "RUB"),
                 new(amortAfter, 100, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 10, 10000, 9000, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 100000d).SetName("CapitalDays_IgnoresAmortizationsOutsideSession");
        }
        {
            // Полное погашение введено финальной продажей; повторно вычитать его нельзя.
            // При отсутствии даты погашения сумма 1000 равна начальному номиналу: 1000 × 20 = 20000.
            var start = new DateOnly(2026, 11, 1);
            var redemptionDate = new DateOnly(2026, 11, 11);
            var end = new DateOnly(2026, 11, 21);
            var id = Guid.Parse("80000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 1, 1000, 0),
                new(Guid.Parse("80000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 1, 1000, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-8", "TQCB", "RUB", "Bond 8", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(redemptionDate, 1000, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 1, 1000, 1000, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 20000d).SetName("CapitalDays_FullRepaymentWithoutMaturityDate");
        }
        {
            // До покупки погашено 900 из 1000; выплата 100 является финальным погашением.
            // Купили бумагу за 100; финальное погашение вводится продажей: 100 × 20 = 2000.
            var earlierAmortDate = new DateOnly(2026, 10, 21);
            var start = new DateOnly(2026, 11, 1);
            var redemptionDate = new DateOnly(2026, 11, 11);
            var end = new DateOnly(2026, 11, 21);
            var id = Guid.Parse("90000000-0000-0000-0000-000000000001");
            var trades = new ClosedSessionTrade[]
            {
                new(id, start, TradeSide.Buy, 1, 100, 0),
                new(Guid.Parse("90000000-0000-0000-0000-000000000002"), end, TradeSide.Sell, 1, 100, 0)
            };
            var instrument = new ClosedSessionInstrument("CAPITAL-9", "TQCB", "RUB", "Bond 9", "RUB",
                "Амортизируемая облигация", "", 12, 1000, null, trades, [],
                [new(earlierAmortDate, 900, null, null, 1000, "RUB"),
                 new(redemptionDate, 100, null, null, 1000, "RUB")], []);
            var input = new ClosedPositionBuildInput(instrument, id, start, end, 1, 100, 100, 0, [], DateTimeOffset.UnixEpoch);
            yield return new TestCaseData(input, 2000d).SetName("CapitalDays_FinalRepaymentAfterEarlierAmortization");
        }
    }
}
