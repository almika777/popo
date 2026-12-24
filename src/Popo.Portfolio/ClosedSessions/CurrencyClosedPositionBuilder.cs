using Popo.Core.Enums;
using Popo.Portfolio;
using Popo.Portfolio.Persistence;
using Popo.Core.Common;
using Popo.Portfolio.Extensions;

namespace Popo.Portfolio.ClosedSessions;

/// <summary>Рассчитывает результат закрытой валютной позиции в рублях.</summary>
/// <remarks>
/// Источники и правила расчёта:
/// <list type="bullet">
/// <item>Сделки поступают из PortfolioTrades через ClosedPositionSessionSourceProvider.
/// Цена и НКД указаны за одну бумагу, комиссия — за всю сделку, валюта — валюта торгов.</item>
/// <item>НКД сделки берётся из самой сделки: при покупке вычитается, при продаже прибавляется.
/// <item>Купоны и дата фиксации поступают из MoexCouponsEntities. Рассчитываются выплаты,
/// на которые позиция имела право, в том числе после её закрытия. Данные MOEX не подтверждают
/// фактическое зачисление брокером; неизвестное право или ненаступившая выплата делают итог неполным.</item>
/// <item>Рублёвые суммы сделок не конвертируются повторно. Для иностранных валют используются
/// курсы из CurrencyRates на дату сделки; купон переводится по применимому курсу на дату выплаты,
/// если достоверная рублёвая сумма выплаты не предоставлена.</item>
/// <item>Тело — рублёвая чистая выручка минус рублёвая чистая стоимость покупок;
/// купонный доход — выплаты плюс НКД продаж минус НКД покупок; итог — тело плюс купонный
/// доход минус комиссии. Налоги не учитываются.</item>
/// <item>Капитал-дни считаются интервалами: цена покупки, НКД и комиссия переводятся в рубли
/// на дату покупки, затем вложенный остаток умножается на дни владения; при частичной продаже
/// он уменьшается пропорционально. Ежедневная переоценка по курсу не производится.</item>
/// <item>Отсутствие необходимых данных или курса делает зависимые показатели недоступными
/// с указанием причины, а не заменяет их нулём.</item>
/// </list>
/// </remarks>
public sealed class CurrencyClosedPositionBuilder : DefaultClosedPositionBuilder
{
    public override string Kind => "Currency";

    public override ClosedPositionSession Build(ClosedPositionBuildInput input)
    {
        var rates = new CurrencyRates(input.Instrument.CurrencyRates);
        var trades = CalculateTrades(input, rates);
        var payments = CalculateCouponPayments(input, rates);
        double? couponIncome = payments.Amount + trades.SoldAccrued - trades.BoughtAccrued;
        double? body = trades.Sold - trades.Bought;
        double? total = body + couponIncome - trades.Commission;
        double? totalPercent = trades.Bought > 0 ? total / trades.Bought * 100 : null;
        double? annualized = trades.CapitalDays > 0 ? total * 365 / trades.CapitalDays * 100 : null;
        var reason = string.Join(" ", new[] { trades.Reason, payments.IncompleteReason }
            .Where(value => !string.IsNullOrWhiteSpace(value)));

        return new ClosedPositionSession(
            input.SessionId, input.Instrument.SecId, input.Instrument.BoardId, input.Instrument.CurrencyId,
            input.Instrument.ShortName, input.StartDate, input.EndDate,
            input.EndDate.DayNumber - input.StartDate.DayNumber, input.BoughtQuantity,
            trades.Bought.Round(), trades.Sold.Round(), trades.Commission.Round(), 0,
            body.Round(), couponIncome.Round(), total.Round(), totalPercent.Round(), annualized.Round(),
            total.HasValue && reason.Length == 0, reason.Length == 0 ? null : reason, Kind, input.CalculatedAt)
        { ResultCurrencyId = "RUB" };
    }

    private static TradeAmounts CalculateTrades(ClosedPositionBuildInput input, CurrencyRates rates)
    {
        double? bought = 0, sold = 0, commission = 0, boughtAccrued = 0, soldAccrued = 0;
        double? invested = 0, capitalDays = 0;
        double quantity = 0;
        var previousDate = input.StartDate;
        string? reason = null;
        foreach (var trade in input.Instrument.Trades)
        {
            capitalDays += invested * (trade.Date.DayNumber - previousDate.DayNumber);
            var rate = rates.Get(input.Instrument.CurrencyId, trade.Date);
            if (!rate.HasValue)
                reason ??= $"Неизвестен курс {input.Instrument.CurrencyId} на {trade.Date:yyyy-MM-dd}.";
            var clean = trade.Price * trade.Quantity * rate;
            var accrued = trade.AccruedInterest * trade.Quantity * rate;
            var fee = trade.Commission * rate;
            commission += fee;
            if (trade.Side == TradeSide.Buy)
            {
                bought += clean;
                boughtAccrued += accrued;
                invested += clean + accrued + fee;
                quantity += trade.Quantity;
            }
            else
            {
                sold += clean;
                soldAccrued += accrued;
                invested *= (quantity - trade.Quantity) / quantity;
                quantity -= trade.Quantity;
            }
            previousDate = trade.Date;
        }
        capitalDays += invested * (input.EndDate.DayNumber - previousDate.DayNumber);
        return new TradeAmounts(bought, sold, commission, boughtAccrued, soldAccrued, capitalDays, reason);
    }

    private static ClosedSessionIncome CalculateCouponPayments(ClosedPositionBuildInput input, CurrencyRates rates)
    {
        var coupons = input.Instrument.Coupons.Distinct().OrderBy(coupon => coupon.StartDate).ToArray();
        if (coupons.Length == 0)
            return input.Instrument.CouponFrequency == 0
                ? new ClosedSessionIncome(0)
                : new ClosedSessionIncome(null, "Неизвестен купонный график.");

        // Перекрывающиеся периоды не позволяют однозначно определить купон.
        DateOnly? previousEnd = null;
        foreach (var coupon in coupons.Where(coupon => coupon.EndDate > input.StartDate && coupon.StartDate <= input.EndDate))
        {
            if (previousEnd.HasValue && coupon.StartDate < previousEnd.Value)
                return new ClosedSessionIncome(null, $"Неоднозначный купонный период на {coupon.StartDate:yyyy-MM-dd}.");
            previousEnd = coupon.EndDate;
        }

        // График должен покрывать весь срок сессии, иначе право на выплату невозможно восстановить.
        var coveredUntil = input.StartDate;
        foreach (var coupon in coupons)
        {
            if (coupon.EndDate <= coveredUntil || coupon.StartDate > input.EndDate)
                continue;
            if (coupon.StartDate > coveredUntil)
                return new ClosedSessionIncome(null, $"Пропущен купонный период на {coveredUntil:yyyy-MM-dd}.");
            coveredUntil = coupon.EndDate;
        }
        if (coveredUntil < input.EndDate)
            return new ClosedSessionIncome(null, $"Пропущен купонный период на {coveredUntil:yyyy-MM-dd}.");

        var today = DateOnly.FromDateTime(MoscowTime.ToMoscow(input.CalculatedAt).DateTime);
        double total = 0;
        foreach (var coupon in coupons)
        {
            if (coupon.EndDate < input.StartDate || coupon.StartDate > input.EndDate)
                continue;
            if (!coupon.RecordDate.HasValue)
                return new ClosedSessionIncome(null, $"Неизвестна дата фиксации купона {coupon.EndDate:yyyy-MM-dd}.");
            var recordDate = coupon.RecordDate.Value;
            if (recordDate < input.StartDate)
                continue;
            var previousWeekday = recordDate.AddDays(-1);
            while (previousWeekday.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                previousWeekday = previousWeekday.AddDays(-1);
            if (previousWeekday <= input.EndDate &&
                input.Instrument.Trades.Any(trade => trade.Date >= previousWeekday && trade.Date <= recordDate))
                return new ClosedSessionIncome(null, $"Неизвестно право на купон {coupon.EndDate:yyyy-MM-dd}: нет даты расчётов сделки около даты фиксации.");
            if (recordDate > input.EndDate)
                continue;
            var quantity = input.Holdings
                .Where(holding => holding.From <= recordDate && recordDate < holding.To)
                .Sum(holding => holding.Quantity);
            if (quantity <= 0)
                continue;
            if (coupon.EndDate > today)
                return new ClosedSessionIncome(null, $"Купон {coupon.EndDate:yyyy-MM-dd} ещё не выплачен.");
            var amount = coupon.ValueInRub;
            if (amount is not >= 0)
            {
                var rate = rates.Get(coupon.FaceUnit, coupon.EndDate);
                amount = coupon.Value is >= 0 ? coupon.Value * rate : null;
            }
            if (amount is not >= 0)
                return new ClosedSessionIncome(null, $"Неизвестна сумма купона или курс {coupon.FaceUnit} на {coupon.EndDate:yyyy-MM-dd}.");
            total += quantity * amount.Value;
        }
        return new ClosedSessionIncome(total);
    }

    private sealed record TradeAmounts(
        double? Bought, double? Sold, double? Commission, double? BoughtAccrued,
        double? SoldAccrued, double? CapitalDays, string? Reason);

    private sealed class CurrencyRates
    {
        private readonly Dictionary<string, ClosedSessionCurrencyRate[]> _rates;

        public CurrencyRates(IReadOnlyList<ClosedSessionCurrencyRate> rates)
        {
            _rates = rates.Where(rate => rate.UnitRate > 0 && double.IsFinite(rate.UnitRate))
                .GroupBy(rate => Normalize(rate.Currency))
                .ToDictionary(group => group.Key, group => group.OrderBy(rate => rate.Date).ToArray());
        }

        public double? Get(string currency, DateOnly date)
        {
            var key = Normalize(currency);
            if (key == "RUB")
                return 1;
            if (!_rates.TryGetValue(key, out var rates))
                return null;
            var low = 0;
            var high = rates.Length - 1;
            var found = -1;
            while (low <= high)
            {
                var middle = low + (high - low) / 2;
                if (rates[middle].Date <= date)
                {
                    found = middle;
                    low = middle + 1;
                }
                else
                    high = middle - 1;
            }
            return found >= 0 ? rates[found].UnitRate : null;
        }

        private static string Normalize(string currency) => currency.Trim().ToUpperInvariant() switch
        {
            "SUR" or "RUR" => "RUB",
            var value => value
        };
    }
}
