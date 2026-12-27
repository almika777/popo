using Popo.MarketData;
using Popo.Core.Enums;
using Popo.Recommendations;

namespace Popo.Recommendations.Models;

public sealed record InvestmentStrategySettingsRequest(
    CreditRating MinimumRating,
    int? MinimumMaturityDays,
    int? MaximumMaturityDays,
    double MinimumMedianDailyVolume,
    int OfferWindowDays,
    double MaximumYtm = 30d,
    double MinimumYtm = 15d,
    BondInstrumentType InstrumentType = BondInstrumentType.Any,
    string? FaceUnit = null,
    string? CurrencyId = null)
{
    public InvestmentStrategySettings ToDomain() => new(
        MinimumRating,
        MinimumMaturityDays,
        MaximumMaturityDays,
        MinimumMedianDailyVolume,
        OfferWindowDays,
        MaximumYtm,
        MinimumYtm,
        InstrumentType,
        NormalizeCurrency(FaceUnit),
        NormalizeCurrency(CurrencyId));

    private static string? NormalizeCurrency(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
}

public sealed record InvestmentStrategySettingsResponse(
    CreditRating MinimumRating,
    int? MinimumMaturityDays,
    int? MaximumMaturityDays,
    double MinimumMedianDailyVolume,
    int OfferWindowDays,
    double MaximumYtm = 30d,
    double MinimumYtm = 15d,
    BondInstrumentType InstrumentType = BondInstrumentType.Any,
    string? FaceUnit = null,
    string? CurrencyId = null);

public sealed record InvestmentStrategyPresetRequest(string Name, InvestmentStrategySettingsRequest Settings);
public sealed record InvestmentStrategyPresetResponse(int Id, string Name, InvestmentStrategySettingsResponse Settings);

public sealed record CashRecommendationsPageResponse(
    IReadOnlyList<InvestmentStrategyPresetResponse> Presets,
    IReadOnlyList<string> TradingCurrencies,
    IReadOnlyList<string> FaceUnits,
    IReadOnlyList<RecommendationIssuer>? Issuers = null,
    IReadOnlyList<int>? ExcludedIssuerIds = null);

public sealed record RecommendationIssuer(int Id, string Name);
public sealed record UpdateExcludedIssuersRequest(int[] IssuerIds);

public sealed record CashRecommendationBondResponse(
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

public sealed record CashRecommendationResponse(
    DateTimeOffset SnapshotTime,
    IReadOnlyList<CashRecommendationBondResponse> Bonds);

public static class CashInvestmentRecommendationApiMapper
{
    /// <summary>Преобразует сохранённый пресет стратегии в API-ответ.</summary>
    /// <param name="preset">Пресет с настройками и признаком активности.</param>
    /// <returns>Пресет в формате ответа API.</returns>
    public static InvestmentStrategyPresetResponse ToResponse(InvestmentStrategyPreset preset) => new(preset.Id, preset.Name, ToResponse(preset.Settings));

    /// <summary>Преобразует настройки инвестиционной стратегии в API-ответ.</summary>
    /// <param name="settings">Настройки стратегии.</param>
    /// <returns>Настройки в формате ответа API.</returns>
    public static InvestmentStrategySettingsResponse ToResponse(InvestmentStrategySettings settings) => new(
        settings.MinimumRating,
        settings.MinimumMaturityDays,
        settings.MaximumMaturityDays,
        settings.MinimumMedianDailyVolume,
        settings.OfferWindowDays,
        settings.MaximumYtm,
        settings.MinimumYtm,
        settings.InstrumentType,
        settings.FaceUnit,
        settings.CurrencyId);

}

public static class CashRecommendationApiMapper
{
    public static CashRecommendationResponse ToResponse(
        IReadOnlyList<BondCandidate> candidates) => new(
        DateTimeOffset.UtcNow,
        candidates
            .Select(x => new CashRecommendationBondResponse(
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
            .ToArray());
}
