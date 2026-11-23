namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class DefaultClosedPositionBuilder : IClosedPositionBuilder
{
    public string Kind => "Default";

    public ClosedPositionSession Build(ClosedPositionBuildInput input)
    {
        var coupon = new ClosedSessionCouponAccrualCalculator()
            .Calculate(input.Instrument, input.Holdings);

        return ClosedPositionResultAssembler.Build(input, Kind, coupon, new ClosedSessionIncome(0));
    }
}