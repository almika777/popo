namespace Popo.Portfolio.Returns;

public sealed class PortfolioReturnOptions
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public bool IncludeLqdt { get; init; } = true;
    public bool IncludeIndexedBond { get; init; } = true;
    public bool IncludeTmon { get; init; }
}
