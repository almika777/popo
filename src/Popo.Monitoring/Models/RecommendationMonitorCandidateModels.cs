using Popo.MarketData;
using Popo.Core.Enums;
using Popo.Monitoring;

namespace Popo.Monitoring.Models;

public sealed record RecommendationMonitorCandidateResponse(
    string SecId,
    string BoardId,
    string? ShortName,
    int IssuerId,
    string IssuerName,
    string CurrencyId,
    double Ytm,
    double BuyPrice,
    CreditRating Rating,
    DateOnly MaturityDate,
    DateOnly? OfferDate,
    BondCouponType CouponType,
    double MedianDailyVolume,
    DateOnly YieldDate,
    BondYieldDateType YieldDateType,
    BondYieldCalculationResponse Calculation);

public sealed record BondYieldCalculationResponse(
    DateOnly SettlementDate,
    double MarketPricePercent,
    double CleanPrice,
    double AccruedInterest,
    double DirtyPrice,
    double FaceValue,
    IReadOnlyList<BondYieldCashFlowResponse> CashFlows);

public sealed record BondYieldCashFlowResponse(
    DateOnly Date,
    double Amount,
    BondYieldCashFlowType Type,
    bool IsProjected);

public static class RecommendationMonitorCandidateApiMapper
{
    public static IReadOnlyList<RecommendationMonitorCandidateResponse> ToResponse(
        IReadOnlyList<BondCandidate> candidates) => candidates
            .Select(x => new RecommendationMonitorCandidateResponse(
                x.SecId,
                x.BoardId,
                x.ShortName,
                x.IssuerId,
                x.IssuerName,
                x.CurrencyId,
                x.Ytm,
                x.BuyPrice,
                x.Rating,
                x.MaturityDate,
                x.OfferDate,
                x.CouponType,
                x.MedianDailyVolume,
                x.YieldDate,
                x.YieldDateType,
                new BondYieldCalculationResponse(
                    x.Calculation.SettlementDate,
                    x.Calculation.MarketPricePercent,
                    x.Calculation.CleanPrice,
                    x.Calculation.AccruedInterest,
                    x.Calculation.DirtyPrice,
                    x.Calculation.FaceValue,
                    x.Calculation.CashFlows
                        .Select(flow => new BondYieldCashFlowResponse(
                            flow.Date,
                            flow.Amount,
                            flow.Type,
                            flow.IsProjected))
                        .ToArray())))
            .ToArray();
}
