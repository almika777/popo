using Popo.Core.Enums;
using Popo.MarketData;
using Popo.Portfolio.Models;

namespace Popo.Portfolio.Position.Builders;

public sealed class AmortizingOpenPositionBuilder : IOpenPositionBuilder
{
    public PositionResponse Build(OpenPositionBuildInput input)
    {
        var currency = input.Trades[0].CurrencyId;
        var position = SameCurrency(input.Security.FaceUnit, currency)
            ? new FloaterOpenPositionBuilder().Build(input)
            : new CurrencyOpenPositionBuilder().Build(input);
        var amortization = CalculateRetainedAmortization(input, currency);
        return position with
        {
            AmortizationIncome = amortization,
            UnrealizedPnl = position.UnrealizedPnl + amortization,
            TotalPnl = position.TotalPnl + amortization
        };
    }

    /// <summary>Учитывает выплаты только по бумагам, которыми владели до даты выплаты и которые остались в позиции.</summary>
    private static double CalculateRetainedAmortization(OpenPositionBuildInput input, string currency)
    {
        var trades = input.Trades.GroupBy(trade => trade.TradeDate).ToDictionary(group => group.Key,
            group => group.OrderBy(trade => trade.Id).ToArray());
        var payments = input.Amortizations.Where(item => item.AmortDate <= input.AsOf)
            .GroupBy(item => item.AmortDate).ToDictionary(group => group.Key, group => group.ToArray());
        var dates = trades.Keys.Concat(payments.Keys).Distinct().OrderBy(date => date);
        var quantity = 0;
        double retained = 0, repaidNominal = 0;
        foreach (var date in dates)
        {
            var openingQuantity = quantity;
            var sold = 0;
            if (trades.TryGetValue(date, out var dayTrades))
            {
                foreach (var trade in dayTrades)
                {
                    if (trade.Side == TradeSide.Buy)
                    {
                        quantity += trade.Quantity;
                        continue;
                    }

                    sold += trade.Quantity;
                    retained *= (double)(quantity - trade.Quantity) / quantity;
                    quantity -= trade.Quantity;
                }
            }

            if (!payments.TryGetValue(date, out var dayPayments)) continue;
            var eligible = Math.Max(0, openingQuantity - sold);
            foreach (var payment in dayPayments)
            {
                var initial = payment.InitialFaceValue > 0 ? payment.InitialFaceValue : input.Security.InitialFaceValue;
                double? nominal = payment.Value is >= 0 ? payment.Value
                    : payment.ValuePercent is >= 0 && initial > 0 ? initial * payment.ValuePercent / 100 : null;
                var isFinal = input.Security.MatDate is { } maturity && date >= maturity
                    || initial > 0 && nominal.HasValue && repaidNominal + nominal.Value >= initial - 0.000001;
                if (nominal.HasValue) repaidNominal += nominal.Value;
                if (eligible == 0 || isFinal || !nominal.HasValue) continue;
                retained += eligible * ConvertPayment(payment, nominal.Value, currency, input);
            }
        }
        return retained;
    }

    private static double ConvertPayment(BondAmortizationReference payment, double amount, string currency,
        OpenPositionBuildInput input)
    {
        if (SameCurrency(payment.FaceUnit, currency)) return amount;
        var rub = payment.ValueInRub ?? amount * RateToRub(payment.FaceUnit, payment.AmortDate, input);
        return rub / RateToRub(currency, payment.AmortDate, input);
    }

    private static double RateToRub(string currency, DateOnly date, OpenPositionBuildInput input)
    {
        if (PositionCurrencyRates.IsRubleCurrency(currency)) return 1;
        return input.CurrencyRates
            .Where(rate => string.Equals(rate.CurrencyId, currency, StringComparison.OrdinalIgnoreCase)
                && rate.RateDate <= date && double.IsFinite(rate.RateToRub) && rate.RateToRub > 0)
            .OrderByDescending(rate => rate.RateDate).FirstOrDefault()?.RateToRub
            ?? throw new InvalidOperationException($"Нет курса {currency} для амортизации на {date:yyyy-MM-dd}.");
    }

    private static bool SameCurrency(string first, string second)
        => string.Equals(first, second, StringComparison.OrdinalIgnoreCase)
           || PositionCurrencyRates.IsRubleCurrency(first) && PositionCurrencyRates.IsRubleCurrency(second);
}
