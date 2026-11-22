using Popo.Core.Extensions;

namespace Popo.Core.Portfolio.ClosedSessions;

internal static class ClosedPositionResultAssembler
{
    public static ClosedPositionSession Build(
        ClosedPositionBuildInput input,
        string builderKind,
        ClosedSessionIncome coupon,
        ClosedSessionIncome amortization)
    {
        var bodyPnl = input.SoldCleanAmount + amortization.Amount - input.BoughtCleanAmount;
        var totalPnl = bodyPnl + coupon.Amount - input.Commission;
        double? totalPnlPercent = input.BoughtCleanAmount > 0
            ? totalPnl / input.BoughtCleanAmount * 100
            : null;
        double? annualizedPnlPercent = input.InvestedCapitalDays > 0 && totalPnl.HasValue
            ? totalPnl.Value * 365 / input.InvestedCapitalDays * 100
            : null;
        var incompleteReason = string.Join(" ",
            new[] { coupon.IncompleteReason, amortization.IncompleteReason }
                .Where(reason => !string.IsNullOrEmpty(reason)));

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
            AmortizationIncome: amortization.Amount.Round(),
            BodyPnl: bodyPnl.Round(),
            CouponIncome: coupon.Amount.Round(),
            TotalPnl: totalPnl.Round(),
            TotalPnlPercent: totalPnlPercent.Round(),
            AnnualizedPnlPercent: annualizedPnlPercent.Round(),
            IsComplete: coupon.Amount.HasValue && amortization.Amount.HasValue,
            IncompleteReason: incompleteReason.Length > 0 ? incompleteReason : null,
            CalculatorKind: builderKind,
            CalculatedAt: input.CalculatedAt);
    }
}