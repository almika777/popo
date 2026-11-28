namespace Popo.Core.Portfolio.ClosedSessions;

public sealed class ClosedPositionBuilderFactory
{
    public IClosedPositionBuilder Create(ClosedSessionInstrument instrument) => instrument.BondType switch
    {
        "Флоатер" or "Облигация с плавающим купоном" => new FloaterClosedPositionBuilder(),
        "Валютная облигация" or "Валютные облигации" => new CurrencyClosedPositionBuilder(),
        "Амортизируемая облигация" => new AmortizingClosedPositionBuilder(),
        _ => new DefaultClosedPositionBuilder()
    };
}