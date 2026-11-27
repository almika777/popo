namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class AmortizingClosedPositionBuilder : DefaultClosedPositionBuilder
{
    public override string Kind => "Amortizing";

    public override ClosedPositionSession Build(ClosedPositionBuildInput input)
        => CreateUnavailableResult(input);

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
