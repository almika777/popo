using Popo.Core.Enums;
using Popo.Portfolio;
using Popo.Portfolio.Extensions;

namespace Popo.Portfolio.ClosedSessions;

public class DefaultClosedPositionBuilder : IClosedPositionBuilder
{
    public virtual string Kind => "Default";

    public virtual ClosedPositionSession Build(ClosedPositionBuildInput input)
    {
        var coupon = CalculateCouponIncome(input);
        return CreateResult(input, coupon, CalculateInvestedCapitalDays(input));
    }

    /// <summary>Сумма вложенного капитала, взвешенная на дни его фактического удержания.</summary>
    /// <remarks>Вложенный капитал оставшегося количества включает НКД и комиссию покупки.</remarks>
    protected internal virtual double? CalculateInvestedCapitalDays(ClosedPositionBuildInput input)
    {
        var previousDate = input.StartDate;
        double quantity = 0;
        double investedCapital = 0;
        double capitalDays = 0;

        foreach (var trade in input.Instrument.Trades
                     .Where(trade => trade.Date >= input.StartDate && trade.Date <= input.EndDate)
                     .OrderBy(trade => trade.Date))
        {
            capitalDays += investedCapital * (trade.Date.DayNumber - previousDate.DayNumber);
            ApplyTradeToCapital(trade, ref quantity, ref investedCapital);
            previousDate = trade.Date;
        }

        return capitalDays + investedCapital * (input.EndDate.DayNumber - previousDate.DayNumber);
    }

    /// <summary>Изменяет вложенный капитал и количество при покупке или продаже.</summary>
    protected static void ApplyTradeToCapital(ClosedSessionTrade trade, ref double quantity, ref double investedCapital)
    {
        if (trade.Side == TradeSide.Buy)
        {
            quantity += trade.Quantity;
            investedCapital += trade.Quantity * (trade.Price + trade.AccruedInterest) + trade.Commission;
        }
        else
        {
            investedCapital *= (quantity - trade.Quantity) / quantity;
            quantity -= trade.Quantity;
        }
    }
    /// <summary>Начисляет купон за дни владения; день продажи не включается.</summary>
    protected virtual ClosedSessionIncome CalculateCouponIncome(ClosedPositionBuildInput input)
    {
        double total = 0;
        var periods = input.Instrument.Coupons
            .DistinctBy(period => (period.StartDate, period.EndDate, period.Value, period.ValueInRub, period.FaceUnit))
            .ToArray();
        foreach (var holding in input.Holdings)
        {
            for (var date = holding.From; date < holding.To; date = date.AddDays(1))
            {
                var matching = periods.Where(period => period.StartDate <= date && date < period.EndDate).ToArray();
                if (matching.Length == 0 && input.Instrument.CouponFrequency == 0 && periods.Length == 0)
                    continue;
                if (matching.Length != 1)
                    return new ClosedSessionIncome(null,
                        $"Купонный график отсутствует или неоднозначен на {date:yyyy-MM-dd}.");

                var period = matching[0];
                var coupon = SelectCouponPeriod(period, periods, date);
                if (coupon.IncompleteReason is not null)
                    return new ClosedSessionIncome(null, coupon.IncompleteReason);
                var amount = ConvertCoupon(coupon.Period, input.Instrument, date);
                if (!amount.HasValue)
                    return new ClosedSessionIncome(null,
                        $"Неизвестна сумма купона или валютный курс для периода {period.StartDate:yyyy-MM-dd} — {period.EndDate:yyyy-MM-dd}.");
                total += holding.Quantity * amount.Value / (period.EndDate.DayNumber - period.StartDate.DayNumber);
            }
        }
        return new ClosedSessionIncome(total);
    }

    /// <summary>Выбирает купон, применяемый к периоду владения.</summary>
    protected virtual (ClosedSessionCoupon Period, string? IncompleteReason) SelectCouponPeriod(
        ClosedSessionCoupon period, IReadOnlyList<ClosedSessionCoupon> periods, DateOnly date)
        => (period, null);

    /// <summary>Формирует итоговые показатели сессии из купонов и сделок.</summary>
    protected virtual ClosedPositionSession CreateResult(
        ClosedPositionBuildInput input, ClosedSessionIncome coupon, double? investedCapitalDays)
    {
        var bodyPnl = input.SoldCleanAmount - input.BoughtCleanAmount;
        var totalPnl = bodyPnl + coupon.Amount - input.Commission;
        double? totalPnlPercent = input.BoughtCleanAmount > 0
            ? totalPnl / input.BoughtCleanAmount * 100 : null;
        double? annualizedPnlPercent = investedCapitalDays > 0 && totalPnl.HasValue
            ? totalPnl.Value * 365 / investedCapitalDays.Value * 100 : null;
        var incompleteReason = coupon.IncompleteReason;

        return new ClosedPositionSession(
            Id: input.SessionId,
            SecId: input.Instrument.SecId,
            BoardId: input.Instrument.BoardId,
            CurrencyId: input.Instrument.CurrencyId,
            ShortName: input.Instrument.ShortName,
            StartDate: input.StartDate,
            EndDate: input.EndDate,
            HoldingDays: input.EndDate.DayNumber - input.StartDate.DayNumber,
            BoughtQuantity: input.BoughtQuantity,
            BoughtCleanAmount: input.BoughtCleanAmount,
            SoldCleanAmount: input.SoldCleanAmount,
            Commission: input.Commission.Round(),
            AmortizationIncome: 0,
            BodyPnl: bodyPnl.Round(),
            CouponIncome: coupon.Amount.Round(),
            TotalPnl: totalPnl.Round(),
            TotalPnlPercent: totalPnlPercent.Round(),
            AnnualizedPnlPercent: annualizedPnlPercent.Round(),
            IsComplete: coupon.Amount.HasValue,
            IncompleteReason: string.IsNullOrEmpty(incompleteReason) ? null : incompleteReason,
            CalculatorKind: Kind,
            CalculatedAt: input.CalculatedAt);
    }

    /// <summary>Показывает недоступный результат для ещё не реализованного типа облигации.</summary>
    protected ClosedPositionSession CreateUnavailableResult(ClosedPositionBuildInput input)
        => CreateResult(input, new ClosedSessionIncome(null, "Расчёт для этого типа облигации ещё не реализован."), CalculateInvestedCapitalDays(input))
            with { AmortizationIncome = null, BodyPnl = null };

    /// <summary>Переводит сумму купона в валюту торгов по опубликованной рублёвой сумме или историческому курсу.</summary>
    protected virtual double? ConvertCoupon(ClosedSessionCoupon coupon, ClosedSessionInstrument instrument, DateOnly date)
    {
        if (NormalizeCurrency(coupon.FaceUnit) == NormalizeCurrency(instrument.CurrencyId) && coupon.Value is >= 0)
            return coupon.Value;
        if (IsRuble(instrument.CurrencyId) && coupon.ValueInRub is >= 0)
            return coupon.ValueInRub;
        var tradingRate = GetRate(instrument.CurrencyId, date, instrument.CurrencyRates);
        if (tradingRate is not > 0)
            return null;
        if (coupon.ValueInRub is >= 0)
            return coupon.ValueInRub / tradingRate;
        var faceRate = GetRate(coupon.FaceUnit, date, instrument.CurrencyRates);
        return coupon.Value is >= 0 && faceRate is > 0 ? coupon.Value * faceRate / tradingRate : null;
    }

    /// <summary>Распознаёт RUB, включая исторические обозначения SUR и RUR.</summary>
    private static bool IsRuble(string currency) => NormalizeCurrency(currency) == "RUB";

    private static double? GetRate(string currency, DateOnly date, IReadOnlyList<ClosedSessionCurrencyRate> rates)
        => IsRuble(currency) ? 1 : rates
            .Where(rate => NormalizeCurrency(rate.Currency) == NormalizeCurrency(currency)
                           && rate.Date <= date && rate.UnitRate > 0)
            .OrderByDescending(rate => rate.Date).Select(rate => (double?)rate.UnitRate).FirstOrDefault();

    private static string NormalizeCurrency(string currency) => currency.Trim().ToUpperInvariant() switch
    {
        "SUR" or "RUR" => "RUB",
        var value => value
    };
}
