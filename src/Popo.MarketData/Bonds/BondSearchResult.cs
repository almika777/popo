namespace Popo.MarketData.Bonds;

public sealed record BondSearchResult(
    string SecId,
    string BoardId,
    string Currency,
    string ShortName,
    double? AccruedInterest,
    double FaceValue,
    string? FaceUnit = null);
