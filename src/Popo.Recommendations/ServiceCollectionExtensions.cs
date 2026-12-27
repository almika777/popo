using Popo.Recommendations.Jobs;
using Microsoft.Extensions.DependencyInjection;
using Popo.Recommendations.Monitoring;
using Popo.Recommendations.Persistence;
using Popo.Recommendations.Services;

namespace Popo.Recommendations;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoRecommendations(this IServiceCollection services)
    {
        services.AddScoped<ICashRecommendationService, CashRecommendationService>();
        services.AddScoped<IBondAssessmentService, BondAssessmentService>();
        services.AddScoped<IRecommendationMonitorCalculationService, RecommendationMonitorCalculationService>();
        services.AddScoped<DefaultCashFlowProvider>();
        services.AddScoped<FloaterCashFlowProvider>();
        services.AddScoped<AmortizingCashFlowProvider>();
        services.AddScoped<CurrencyCashFlowProvider>();
        services.AddScoped<FallbackCashFlowProvider>();
        services.AddScoped<BondCashFlowProviderFactory>(provider => new BondCashFlowProviderFactory(
            provider.GetRequiredService<DefaultCashFlowProvider>(),
            provider.GetRequiredService<FloaterCashFlowProvider>(),
            provider.GetRequiredService<AmortizingCashFlowProvider>(),
            provider.GetRequiredService<CurrencyCashFlowProvider>(),
            provider.GetRequiredService<FallbackCashFlowProvider>()));
        services.AddScoped<ICashInvestmentRecommendationStore, InvestmentStrategySettingsStore>();
        services.AddScoped<IExcludedIssuersStore, ExcludedIssuersStore>();
        services.AddScoped<IExcludedSecurityStore, ExcludedSecurityStore>();
        services.AddScoped<IRecommendationMonitorStore, RecommendationMonitorStore>();
        services.AddScoped<CashRecommendationsPageService>();
        services.AddScoped<CashRecommendationSettingsService>();
        services.AddScoped<RecommendationMonitorsService>();
        services.AddScoped<RecommendationMonitorDispatcher>();
        services.AddScoped<RecommendationMonitorRunner>();
        return services;
    }
}
