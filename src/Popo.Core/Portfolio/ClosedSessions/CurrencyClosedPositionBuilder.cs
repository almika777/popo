namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class CurrencyClosedPositionBuilder : DefaultClosedPositionBuilder
{
    public override string Kind => "Currency";

    public override ClosedPositionSession Build(ClosedPositionBuildInput input)
        => CreateUnavailableResult(input);
}
