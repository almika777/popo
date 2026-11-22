namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class ClosedPositionBuilderFactory
{
    public IClosedPositionBuilder Create(ClosedSessionInstrument instrument)
    {
        var calculator = new ClosedSessionBondCalculatorFactory().Create(instrument);
        return calculator is DefaultClosedSessionBondCalculator
            ? new DefaultClosedPositionBuilder()
            : new ClosedSessionIncomeBuilderAdapter(calculator);
    }
}