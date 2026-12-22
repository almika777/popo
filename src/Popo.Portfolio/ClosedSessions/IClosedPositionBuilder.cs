namespace Popo.Portfolio.ClosedSessions;

public interface IClosedPositionBuilder
{
    string Kind { get; }

    ClosedPositionSession Build(ClosedPositionBuildInput input);
}