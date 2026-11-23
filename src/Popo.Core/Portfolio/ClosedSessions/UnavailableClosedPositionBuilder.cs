namespace Popo.Core.Portfolio.ClosedSessions;

/// <summary>Временный результат для типа облигации без реализованного расчёта.</summary>
public abstract class UnavailableClosedPositionBuilder : IClosedPositionBuilder
{
    public abstract string Kind { get; }

    public ClosedPositionSession Build(ClosedPositionBuildInput input)
    {
        var unavailable = new ClosedSessionIncome(null, "Расчёт для этого типа облигации ещё не реализован.");
        return ClosedPositionResultAssembler.Build(input, Kind, unavailable, new ClosedSessionIncome(null));
    }
}