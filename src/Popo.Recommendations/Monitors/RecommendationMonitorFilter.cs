using Popo.MarketData;
using Popo.Core.Enums;
namespace Popo.Recommendations;

/// <summary>Применяет настройки стратегии и общие исключения к оценкам облигаций.</summary>
public static class RecommendationMonitorFilter
{
    public static List<BondCandidate> Filter(
        IEnumerable<BondAssessment> assessments,
        InvestmentStrategySettings settings,
        CreditRating? maximumRating,
        IReadOnlyCollection<int> excludedIssuerIds,
        IReadOnlyCollection<string> excludedSecurityIds)
    {
        var excludedIssuers = excludedIssuerIds.ToHashSet();
        var excludedSecurities = excludedSecurityIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

        return assessments
            .Where(assessment => assessment.Candidate is not null)
            .Where(assessment =>
            {
                var candidate = assessment.Candidate!.Value;
                return assessment.MeetsMaturityRange && assessment.MeetsOfferWindow &&
                    assessment.MeetsInstrumentType && assessment.Rating >= settings.MinimumRating &&
                    (maximumRating is null || assessment.Rating <= maximumRating.Value) &&
                    IsAllowedByCurrencies(assessment.FaceUnit, assessment.CurrencyId, settings.FaceUnit, settings.CurrencyId) &&
                    candidate.Ytm >= settings.MinimumYtm && candidate.Ytm <= settings.MaximumYtm &&
                    assessment.MedianDailyVolume >= settings.MinimumMedianDailyVolume &&
                    !excludedIssuers.Contains(candidate.IssuerId) && !excludedSecurities.Contains(candidate.SecId);
            })
            .Select(assessment => assessment.Candidate!.Value)
            .ToList();
    }

    private static bool IsAllowedByCurrencies(
        string? actualFaceUnit,
        string? actualCurrencyId,
        string? faceUnit,
        string? currencyId) =>
        (faceUnit is null || string.Equals(actualFaceUnit, faceUnit, StringComparison.OrdinalIgnoreCase)) &&
        (currencyId is null || string.Equals(actualCurrencyId, currencyId, StringComparison.OrdinalIgnoreCase));
}
