namespace Popo.MarketData.Contracts.Iss;

public sealed class MoexIndexHistory
{
    public DateOnly? TradeDate { get; set; }
    public string? SecId { get; set; }
    public double? Close { get; set; }
}
