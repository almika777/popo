using Popo.Core.Enums;
using Popo.MarketData;
using Popo.Recommendations.Monitoring;

namespace Popo.Recommendations;

public sealed class RecommendationMonitorCalculationService(
    IBondAssessmentService bondAssessmentService,
    IExcludedIssuersStore excludedIssuersStore,
    IExcludedSecurityStore excludedSecurityStore) : IRecommendationMonitorCalculationService
{
    public async Task<IReadOnlyList<BondCandidate>> GetRecommendationsAsync(
        InvestmentStrategySettings settings,
        CreditRating? maximumRating,
        CancellationToken cancellationToken)
    {
        var assessmentsTask = bondAssessmentService.GetAssessmentsAsync(settings, cancellationToken);
        var excludedIssuersTask = excludedIssuersStore.GetAsync(cancellationToken);
        var excludedSecuritiesTask = excludedSecurityStore.GetAsync(cancellationToken);
        await Task.WhenAll(assessmentsTask, excludedIssuersTask, excludedSecuritiesTask);

        return RecommendationMonitorFilter.Filter(
            await assessmentsTask,
            settings,
            maximumRating,
            await excludedIssuersTask,
            await excludedSecuritiesTask);
    }
}
