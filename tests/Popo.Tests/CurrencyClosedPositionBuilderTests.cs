using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio;
using Popo.Portfolio.ClosedSessions;

namespace Popo.Tests;

[TestFixture]
public sealed class CurrencyClosedPositionBuilderTests
{
    [TestCaseSource(nameof(ClosedPositionCases))]
    public void Calculate_BuildsClosedPositionFromTrades(
        ClosedSessionInstrument instrument, DateTimeOffset calculatedAt, ClosedPositionSession[]? expected)
    {
        var results = new ClosedPositionSessionCalculator().Calculate(instrument, calculatedAt);

        if (expected is not null)
        {
            Assert.Multiple(() =>
            {
                Assert.That(results, Is.EqualTo(expected));
                Assert.That(results[0].ResultCurrencyId, Is.EqualTo("RUB"));
            });
            return;
        }

        Assert.That(results, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(results[0].CalculatorKind, Is.EqualTo("Currency"));
            Assert.That(results[0].IsComplete, Is.False);
            Assert.That(results[0].CouponIncome, Is.Null);
            Assert.That(results[0].TotalPnl, Is.Null);
            Assert.That(results[0].TotalPnlPercent, Is.Null);
            Assert.That(results[0].AnnualizedPnlPercent, Is.Null);
            Assert.That(results[0].IncompleteReason, Is.Not.Null.And.Not.Empty);
            if (instrument.CurrencyId == "USD")
            {
                Assert.That(results[0].IncompleteReason, Does.Contain("USD"));
                Assert.That(results[0].BoughtCleanAmount, Is.Null);
                Assert.That(results[0].SoldCleanAmount, Is.Null);
                Assert.That(results[0].Commission, Is.Null);
                Assert.That(results[0].BodyPnl, Is.Null);
            }
            else
            {
                Assert.That(results[0].IncompleteReason, Does.Contain("купон").IgnoreCase);
                Assert.That(results[0].BoughtCleanAmount, Is.EqualTo(100_000));
                Assert.That(results[0].SoldCleanAmount, Is.EqualTo(103_000));
                Assert.That(results[0].Commission, Is.EqualTo(100));
                Assert.That(results[0].BodyPnl, Is.EqualTo(3_000));
            }
            Assert.That(results[0].ResultCurrencyId, Is.EqualTo("RUB"));
        });
    }

    private static IEnumerable<TestCaseData> ClosedPositionCases()
    {
        {
            // Одна валютная облигация куплена и продана в рублях, выплат купонов за время владения нет.
            // Тело: 103 000 − 100 000 = 3 000; НКД: 1 350 − 900 = 450.
            // Итог: 3 000 + 450 − 100 комиссии = 3 350; доходность 3,35%.
            // Капитал-дни: (100 000 + 900 НКД + 50 комиссии покупки) × 30 = 3 028 500;
            // годовая оценка: 3 350 × 365 / 3 028 500 × 100 = 40,37%.
            var startDate = new DateOnly(2026, 1, 1);
            var endDate = new DateOnly(2026, 1, 31);
            var couponStartDate = new DateOnly(2025, 12, 1);
            var couponEndDate = new DateOnly(2026, 3, 1);
            var sessionId = Guid.Parse("11000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("11000000-0000-0000-0000-000000000002"), endDate,
                    TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C1", "TQCB", "RUB", "Currency bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, [new(couponStartDate, couponEndDate, 25, null, "USD", new DateOnly(2026, 2, 15))], [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C1", "TQCB", "RUB", "Currency bond", startDate, endDate, 30,
                1, 100_000, 103_000, 100, 0, 3_000, 450, 3_350, 3.35, 40.37,
                true, null, "Currency", calculatedAt);

            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_RubleTradesWithoutCouponPayment");
        }

        {
            // Рублёвые сделки, во время владения выплачен купон 1 800 руб. на бумагу.
            // Тело 3 000; доход 1 800 + 1 350 − 900 = 2 250; комиссии 100; итог 5 150.
            // Капитал-дни: 100 950 × 30 = 3 028 500; доходность 5,15%, годовых 62,07%.
            var startDate = new DateOnly(2026, 1, 1);
            var endDate = new DateOnly(2026, 1, 31);
            var couponDate = new DateOnly(2026, 1, 20);
            var recordDate = new DateOnly(2026, 1, 15);
            var sessionId = Guid.Parse("12000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("12000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2025, 10, 20), couponDate, 20, 1_800, "USD", recordDate),
                new(couponDate, new DateOnly(2026, 4, 20), 20, null, "USD", new DateOnly(2026, 4, 15))
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C2", "TQCB", "RUB", "Paid coupon bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C2", "TQCB", "RUB", "Paid coupon bond", startDate, endDate, 30,
                1, 100_000, 103_000, 100, 0, 3_000, 2_250, 5_150, 5.15, 62.07,
                true, null, "Currency", calculatedAt);
            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_RubleTradesWithCouponPayment");
        }
        {
            // Покупка 1 000 USD + НКД 10 + комиссия 1 при курсе 90; продажа 1 050 + 15 − 1 при курсе 100.
            // Тело 105 000 − 90 000 = 15 000; НКД 1 500 − 900 = 600; комиссии 190; итог 15 410.
            // Капитал-дни: 1 011 × 90 × 30 = 2 729 700; доходность 17,12%, годовых 206,05%.
            var startDate = new DateOnly(2026, 2, 1);
            var endDate = new DateOnly(2026, 3, 3);
            var sessionId = Guid.Parse("13000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 3, 4, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 1_000, 1, 10),
                new(Guid.Parse("13000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 1_050, 1, 15)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2026, 1, 1), new DateOnly(2026, 4, 1), 20, null, "USD", new DateOnly(2026, 3, 27))
            };
            var rates = new ClosedSessionCurrencyRate[] { new(startDate, "USD", 90), new(endDate, "USD", 100) };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C3", "TQOD", "USD", "Dollar trades bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], rates);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C3", "TQOD", "USD", "Dollar trades bond", startDate, endDate, 30,
                1, 90_000, 105_000, 190, 0, 15_000, 600, 15_410, 17.12, 206.05,
                true, null, "Currency", calculatedAt) { ResultCurrencyId = "RUB" };
            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_ConvertsTradeAmountsAtEachTradeDate");
        }
        {
            // Рублёвые сделки; купон 20 USD переводится по курсу 95 на дату выплаты: 1 900 руб.
            // Тело 3 000; доход 1 900 + 1 350 − 900 = 2 350; комиссии 100; итог 5 250.
            // Капитал-дни 3 028 500; доходность 5,25%, годовых 63,27%.
            var startDate = new DateOnly(2026, 1, 1);
            var endDate = new DateOnly(2026, 1, 31);
            var couponDate = new DateOnly(2026, 1, 20);
            var recordDate = new DateOnly(2026, 1, 15);
            var sessionId = Guid.Parse("14000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("14000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2025, 10, 20), couponDate, 20, null, "USD", recordDate),
                new(couponDate, new DateOnly(2026, 4, 20), 20, null, "USD", new DateOnly(2026, 4, 15))
            };
            var rates = new ClosedSessionCurrencyRate[]
            {
                new(startDate, "USD", 90), new(couponDate, "USD", 95), new(endDate, "USD", 100)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C4", "TQCB", "RUB", "Converted coupon bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], rates);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C4", "TQCB", "RUB", "Converted coupon bond", startDate, endDate, 30,
                1, 100_000, 103_000, 100, 0, 3_000, 2_350, 5_250, 5.25, 63.27,
                true, null, "Currency", calculatedAt);
            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_ConvertsCouponAtPaymentDate");
        }
        {
            // 10 бумаг куплены, 4 проданы, купон получен на оставшиеся 6, затем проданы остальные.
            // Тело 22 000; доход 6 × 1 800 + 4 × 1 100 + 6 × 300 − 10 × 900 = 8 000.
            // Комиссии 1 000; итог 29 000; капитал-дни 1 009 500 × 20 + 605 700 × 30 = 38 361 000.
            // Доходность 2,9%, годовых 27,59%.
            var startDate = new DateOnly(2026, 1, 1);
            var partialSaleDate = new DateOnly(2026, 1, 21);
            var recordDate = new DateOnly(2026, 1, 30);
            var couponDate = new DateOnly(2026, 2, 1);
            var endDate = new DateOnly(2026, 2, 20);
            var sessionId = Guid.Parse("15000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 21, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 10, 100_000, 500, 900),
                new(Guid.Parse("15000000-0000-0000-0000-000000000002"), partialSaleDate, TradeSide.Sell, 4, 101_000, 200, 1_100),
                new(Guid.Parse("15000000-0000-0000-0000-000000000003"), endDate, TradeSide.Sell, 6, 103_000, 300, 300)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2025, 11, 1), couponDate, 20, 1_800, "USD", recordDate),
                new(couponDate, new DateOnly(2026, 5, 1), 20, null, "USD", new DateOnly(2026, 4, 25))
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C5", "TQCB", "RUB", "Partial sale currency bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C5", "TQCB", "RUB", "Partial sale currency bond", startDate, endDate, 50,
                10, 1_000_000, 1_022_000, 1_000, 0, 22_000, 8_000, 29_000, 2.9, 27.59,
                true, null, "Currency", calculatedAt);
            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_PartialSaleCouponOnRemainingQuantity");
        }
        {
            // Право на купон возникло 20 января, бумага продана 31 января, выплата поступила 10 февраля.
            // Тело 3 000; доход 1 800 + 1 350 − 900 = 2 250; комиссии 100; итог 5 150.
            // Капитал-дни 3 028 500; доходность 5,15%, годовых 62,07%.
            var startDate = new DateOnly(2026, 1, 1);
            var recordDate = new DateOnly(2026, 1, 20);
            var endDate = new DateOnly(2026, 1, 31);
            var couponDate = new DateOnly(2026, 2, 10);
            var sessionId = Guid.Parse("16000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 2, 11, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("16000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2025, 11, 10), couponDate, 20, 1_800, "USD", recordDate)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C6", "TQCB", "RUB", "Coupon after sale bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            var expected = new ClosedPositionSession(
                sessionId, "RU000A0000C6", "TQCB", "RUB", "Coupon after sale bond", startDate, endDate, 30,
                1, 100_000, 103_000, 100, 0, 3_000, 2_250, 5_150, 5.15, 62.07,
                true, null, "Currency", calculatedAt);
            yield return new TestCaseData(instrument, calculatedAt, new[] { expected })
                .SetName("Calculate_IncludesCouponPaidAfterPositionCloses");
        }
        {
            // Нельзя перевести долларовые сделки в рубли без курса USD: итог недоступен, причина называет валюту.
            var startDate = new DateOnly(2026, 4, 1);
            var endDate = new DateOnly(2026, 5, 1);
            var sessionId = Guid.Parse("17000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 5, 2, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 1_000, 1, 10),
                new(Guid.Parse("17000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 1_050, 1, 15)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2026, 4, 1), new DateOnly(2026, 7, 1), 20, null, "USD", new DateOnly(2026, 6, 25))
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C7", "TQOD", "USD", "Missing USD rate bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            ClosedPositionSession[]? expected = null;
            yield return new TestCaseData(instrument, calculatedAt, expected)
                .SetName("Calculate_MissingTradeCurrencyRateMakesTotalUnavailable");
        }

        {
            // Право на купон возникло до продажи, но дата выплаты ещё не наступила.
            // Будущий купон нельзя показывать полученным: итог сессии пока неполный.
            var startDate = new DateOnly(2026, 6, 1);
            var recordDate = new DateOnly(2026, 6, 20);
            var endDate = new DateOnly(2026, 6, 30);
            var couponDate = new DateOnly(2026, 7, 10);
            var sessionId = Guid.Parse("18000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 7, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("18000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2026, 4, 10), couponDate, 20, 1_800, "USD", recordDate)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C8", "TQCB", "RUB", "Pending coupon bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            ClosedPositionSession[]? expected = null;
            yield return new TestCaseData(instrument, calculatedAt, expected)
                .SetName("Calculate_EntitledCouponNotYetPaidMakesTotalIncomplete");
        }

        {
            // Курс сделки не нужен: суммы в рублях; курс USD для купона отсутствует.
            // Тело 3 000 известно, но купонный доход и общий итог неизвестны.
            var startDate = new DateOnly(2026, 8, 1);
            var recordDate = new DateOnly(2026, 8, 15);
            var couponDate = new DateOnly(2026, 8, 20);
            var endDate = new DateOnly(2026, 8, 31);
            var sessionId = Guid.Parse("19000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 9, 1, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("19000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2026, 5, 20), couponDate, 20, null, "USD", recordDate),
                new(couponDate, new DateOnly(2026, 11, 20), 20, null, "USD", new DateOnly(2026, 11, 15))
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000C9", "TQCB", "RUB", "Missing coupon rate bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            ClosedPositionSession[]? expected = null;
            yield return new TestCaseData(instrument, calculatedAt, expected)
                .SetName("Calculate_MissingCouponRatePreservesKnownTradeAmounts");
        }
        {
            // Продажа в дату фиксации: дата расчётов сделки не хранится, право на купон неизвестно.
            var startDate = new DateOnly(2026, 8, 1);
            var endDate = new DateOnly(2026, 8, 31);
            var couponDate = new DateOnly(2026, 9, 10);
            var sessionId = Guid.Parse("20000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 9, 11, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("20000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2026, 6, 10), couponDate, 20, 1_800, "USD", endDate)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000D0", "TQCB", "RUB", "Record date sale bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            ClosedPositionSession[]? expected = null;
            yield return new TestCaseData(instrument, calculatedAt, expected)
                .SetName("Calculate_TradeOnRecordDateLeavesCouponIncomplete");
        }

        {
            // Продажа в предшествующий фиксации рабочий день: дата расчётов неизвестна.
            var startDate = new DateOnly(2026, 9, 1);
            var endDate = new DateOnly(2026, 9, 14);
            var recordDate = new DateOnly(2026, 9, 15);
            var couponDate = new DateOnly(2026, 9, 20);
            var sessionId = Guid.Parse("21000000-0000-0000-0000-000000000001");
            var calculatedAt = new DateTimeOffset(2026, 9, 21, 9, 30, 0, TimeSpan.FromHours(3));
            var trades = new ClosedSessionTrade[]
            {
                new(sessionId, startDate, TradeSide.Buy, 1, 100_000, 50, 900),
                new(Guid.Parse("21000000-0000-0000-0000-000000000002"), endDate, TradeSide.Sell, 1, 103_000, 50, 1_350)
            };
            var coupons = new ClosedSessionCoupon[]
            {
                new(new DateOnly(2026, 6, 20), couponDate, 20, 1_800, "USD", recordDate)
            };
            var instrument = new ClosedSessionInstrument(
                "RU000A0000D2", "TQCB", "RUB", "Pre-record sale bond", "USD", "Валютная облигация", "",
                4, 1_000, null, trades, coupons, [], []);
            ClosedPositionSession[]? expected = null;
            yield return new TestCaseData(instrument, calculatedAt, expected)
                .SetName("Calculate_TradeBeforeRecordDateLeavesCouponIncomplete");
        }
    }
}
