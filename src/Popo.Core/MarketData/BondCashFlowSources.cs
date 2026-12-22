namespace Popo.Core.MarketData;

public sealed record BondCouponSource(
    DateOnly Date,
    DateOnly PeriodStartDate,
    double? Value,
    double FaceValue,
    double? AnnualRatePercent);

public sealed record BondPrincipalSource(
    DateOnly Date,
    double? Value,
    double? ValuePercent,
    double InitialFaceValue);

