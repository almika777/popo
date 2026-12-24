namespace Popo.Portfolio;

public static class SupportedMoneyMarketFunds
{
    public static readonly IReadOnlyDictionary<string, (string BoardId, string Name)> All =
        new Dictionary<string, (string BoardId, string Name)>(StringComparer.OrdinalIgnoreCase)
        {
            ["LQDT"] = ("TQBR", "LQDT"),
            ["TMON"] = ("TQBR", "TMON")
        };
}
