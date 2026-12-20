using Popo.Core.Bonds;

namespace Popo.Core.Recommendations;

public class CashRecommendationService(
    ICashInvestmentRecommendationStore cashInvestmentRecommendationStore,
    IBondAssessmentService bondAssessmentService,
    IExcludedIssuersStore excludedIssuersStore,
    IExcludedSecurityStore excludedSecurityStore) : ICashRecommendationService
{
    public async Task<List<BondCandidate>> GetRecommendations(CancellationToken ct)
    {
        var settings = await cashInvestmentRecommendationStore.GetSettingsAsync(ct);
        var excludedIssuerIds = await excludedIssuersStore.GetAsync(ct);
        var excludedSecurityIds = await excludedSecurityStore.GetAsync(ct);
        var assessments = await bondAssessmentService.GetAssessmentsAsync(settings, ct);
        return RecommendationMonitorFilter.Filter(assessments, settings, null, excludedIssuerIds, excludedSecurityIds);
    }

    internal static bool IsAllowedByCurrencies(
        BondSecurityDto security,
        string? faceUnit,
        string? currencyId) =>
        IsAllowedByCurrencies(security.FaceUnit, security.CurrencyId, faceUnit, currencyId);

    private static bool IsAllowedByCurrencies(
        string? actualFaceUnit,
        string? actualCurrencyId,
        string? faceUnit,
        string? currencyId) =>
        (faceUnit is null || string.Equals(actualFaceUnit, faceUnit, StringComparison.OrdinalIgnoreCase)) &&
        (currencyId is null || string.Equals(actualCurrencyId, currencyId, StringComparison.OrdinalIgnoreCase));
}

public interface ICashRecommendationService
{
    Task<List<BondCandidate>> GetRecommendations(CancellationToken ct);
}
