namespace Popo.Core.Portfolio.ClosedSessions;

internal sealed class ClosedSessionIncomeBuilderAdapter(IClosedSessionBondCalculator calculator)
    : IClosedPositionBuilder
{
    public string Kind => calculator.Kind;

    public ClosedPositionSession Build(ClosedPositionBuildInput input)
    {
        var coupon = calculator.CalculateCouponIncome(input.Instrument, input.Holdings);
        var amortization = new ClosedSessionAmortizationCalculator()
            .Calculate(input.Instrument, input.Holdings);

        return ClosedPositionResultAssembler.Build(input, Kind, coupon, amortization);
    }
}