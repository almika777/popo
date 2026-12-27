using Popo.Core.Enums;
using Popo.Portfolio;
using Popo.Portfolio.Extensions;

namespace Popo.Portfolio.ClosedSessions;

public sealed class AmortizingClosedPositionBuilder : DefaultClosedPositionBuilder
{
    public override string Kind => "Amortizing";

    /// <summary>Добавляет доход от амортизаций к результату закрытой сессии.</summary>
    protected override ClosedPositionSession CreateResult(ClosedPositionBuildInput input, ClosedSessionIncome coupon, double? capitalDays)
    {
        var result = base.CreateResult(input, coupon, capitalDays);
        var amortization = CalculateAmortizationIncome(input);
        var bodyPnl = input.SoldCleanAmount + amortization.Amount - input.BoughtCleanAmount;
        var totalPnl = bodyPnl + coupon.Amount - input.Commission;
        double? totalPnlPercent = input.BoughtCleanAmount > 0
            ? totalPnl / input.BoughtCleanAmount * 100 : null;
        double? annualizedPnlPercent = capitalDays > 0 && totalPnl.HasValue
            ? totalPnl.Value * 365 / capitalDays.Value * 100 : null;
        var incompleteReason = string.Join(" ",
            new[] { coupon.IncompleteReason, amortization.IncompleteReason }
                .Where(reason => !string.IsNullOrEmpty(reason)));

        return result with
        {
            AmortizationIncome = amortization.Amount.Round(),
            BodyPnl = bodyPnl.Round(),
            TotalPnl = totalPnl.Round(),
            TotalPnlPercent = totalPnlPercent.Round(),
            AnnualizedPnlPercent = annualizedPnlPercent.Round(),
            IsComplete = coupon.Amount.HasValue && amortization.Amount.HasValue && capitalDays.HasValue,
            IncompleteReason = incompleteReason.Length > 0 ? incompleteReason : null
        };
    }

    /// <summary>Начисляет частичные выплаты на ранее купленные бумаги после продаж в дату выплаты.</summary>
    private ClosedSessionIncome CalculateAmortizationIncome(ClosedPositionBuildInput input)
    {
        var (partialAmortizations, uncertainDates) = SelectPartialAmortizations(input);
        double total = 0;
        foreach (var amortization in partialAmortizations)
        {
            var openingQuantity = input.Holdings
                .Where(holding => holding.From < amortization.Date && amortization.Date <= holding.To)
                .Sum(holding => holding.Quantity);
            var soldQuantity = input.Instrument.Trades
                .Where(trade => trade.Date == amortization.Date && trade.Side == TradeSide.Sell)
                .Sum(trade => trade.Quantity);
            var eligibleQuantity = Math.Max(0, openingQuantity - soldQuantity);
            if (eligibleQuantity == 0)
                continue;
            if (uncertainDates.Contains(amortization.Date))
                return new ClosedSessionIncome(null,
                    $"Недостаточно данных для отделения частичной амортизации от погашения на {amortization.Date:yyyy-MM-dd}.");
            var amount = CalculateAmortizationPerBond(input, amortization);
            if (!amount.HasValue)
                return new ClosedSessionIncome(null,
                    $"Неизвестна сумма амортизации или курс на {amortization.Date:yyyy-MM-dd}.");
            total += eligibleQuantity * amount.Value;
        }
        return new ClosedSessionIncome(total);
    }

    /// <summary>Уменьшает вложенный капитал на частичные выплаты амортизации.</summary>
    protected internal override double? CalculateInvestedCapitalDays(ClosedPositionBuildInput input)
    {
        var tradesByDate = input.Instrument.Trades
            .Where(trade => trade.Date >= input.StartDate && trade.Date <= input.EndDate)
            .GroupBy(trade => trade.Date)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var (partialAmortizations, uncertainDates) = SelectPartialAmortizations(input);
        var amortizationsByDate = partialAmortizations
            .GroupBy(amortization => amortization.Date)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var dates = tradesByDate.Keys.Concat(amortizationsByDate.Keys).Distinct().OrderBy(date => date);
        var previousDate = input.StartDate;
        double quantity = 0;
        double investedCapital = 0;
        double capitalDays = 0;

        foreach (var date in dates)
        {
            capitalDays += investedCapital * (date.DayNumber - previousDate.DayNumber);
            var openingQuantity = quantity;
            double soldQuantity = 0;
            if (tradesByDate.TryGetValue(date, out var trades))
            {
                foreach (var trade in trades)
                {
                    if (trade.Side == TradeSide.Sell)
                        soldQuantity += trade.Quantity;
                    ApplyTradeToCapital(trade, ref quantity, ref investedCapital);
                }
            }

            var eligibleQuantity = Math.Max(0, openingQuantity - soldQuantity);
            if (eligibleQuantity > 0 && amortizationsByDate.TryGetValue(date, out var dayAmortizations))
            {
                if (uncertainDates.Contains(date))
                    return null;
                foreach (var amortization in dayAmortizations)
                {
                    var repayment = CalculateAmortizationPerBond(input, amortization);
                    if (!repayment.HasValue)
                        return null;
                    investedCapital -= eligibleQuantity * repayment.Value;
                }
            }
            previousDate = date;
        }

        return capitalDays + investedCapital * (input.EndDate.DayNumber - previousDate.DayNumber);
    }

    /// <summary>Отделяет частичные выплаты от полного погашения с учётом всей истории номинала.</summary>
    private static (List<ClosedSessionAmortization> Partial, HashSet<DateOnly> UncertainDates)
        SelectPartialAmortizations(ClosedPositionBuildInput input)
    {
        var partial = new List<ClosedSessionAmortization>();
        var uncertainDates = new HashSet<DateOnly>();
        double repaidNominal = 0;
        var historyComplete = true;
        foreach (var amortization in input.Instrument.Amortizations.OrderBy(item => item.Date))
        {
            if (amortization.Date > input.EndDate)
                break;
            var initialFace = GetInitialFace(input, amortization);
            var nominalAmount = GetNominalAmount(input, amortization);
            var isFinal = input.Instrument.MaturityDate.HasValue
                    && amortization.Date >= input.Instrument.MaturityDate.Value
                || historyComplete && initialFace > 0 && nominalAmount.HasValue
                    && repaidNominal + nominalAmount.Value >= initialFace - 0.000001;
            if (nominalAmount.HasValue)
                repaidNominal += nominalAmount.Value;
            else
                historyComplete = false;

            if (isFinal || amortization.Date < input.StartDate)
                continue;
            partial.Add(amortization);
            if (!historyComplete || initialFace <= 0)
                uncertainDates.Add(amortization.Date);
        }
        return (partial, uncertainDates);
    }

    private static double GetInitialFace(ClosedPositionBuildInput input, ClosedSessionAmortization amortization)
        => amortization.InitialFaceValue > 0 ? amortization.InitialFaceValue : input.Instrument.InitialFaceValue;

    private static double? GetNominalAmount(ClosedPositionBuildInput input, ClosedSessionAmortization amortization)
    {
        var initialFace = GetInitialFace(input, amortization);
        return amortization.Value is >= 0 ? amortization.Value
            : amortization.ValuePercent is >= 0 && initialFace > 0
                ? initialFace * amortization.ValuePercent / 100 : null;
    }

    /// <summary>Возвращает сумму амортизации на одну бумагу в валюте позиции.</summary>
    private double? CalculateAmortizationPerBond(
        ClosedPositionBuildInput input, ClosedSessionAmortization amortization)
    {
        var amount = GetNominalAmount(input, amortization);
        var payment = new ClosedSessionCoupon(amortization.Date, amortization.Date,
            amount, amortization.ValueInRub, amortization.FaceUnit);
        return ConvertCoupon(payment, input.Instrument, amortization.Date);
    }
}
