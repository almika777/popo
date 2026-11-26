namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class AmortizingClosedPositionBuilder : DefaultClosedPositionBuilder
{
    public override string Kind => "Amortizing";

    public override ClosedPositionSession Build(ClosedPositionBuildInput input)
        => CreateUnavailableResult(input);
}
