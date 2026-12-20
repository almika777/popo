using Microsoft.Extensions.DependencyInjection;
using Popo.Core.Bonds;
using Popo.Core.Portfolio.ClosedSessions;
using Popo.Core.Portfolio;
using Popo.Core.PortfolioReturns;
using Popo.Core.Recommendations;
using Popo.Core.Recommendations.Monitoring;
using Popo.Core.Statistics;

namespace Popo.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoCore(this IServiceCollection services)
    {
        services.AddScoped<IBondsService, BondsService>();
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
        services.AddSingleton<PortfolioReturnCalculator>();
        services.AddSingleton<PortfolioBenchmarkCalculator>();
        services.AddSingleton<PortfolioCurrencyAnalyticsCalculator>();
        services.AddSingleton<BondDailyPriceChangeCalculator>();
        services.AddSingleton<BondDailyTopDeclinesCalculator>();
        services.AddSingleton<BondDailyTopIncreasesCalculator>();
        services.AddSingleton<BondDailyTopTurnoversCalculator>();
        services.AddSingleton<BondDailyChangesCalculator>();
        services.AddScoped<ClosedPositionSessionsService>();
        services.AddScoped<AllPortfoliosClosedSessionsService>();
        return services;
    }
}
