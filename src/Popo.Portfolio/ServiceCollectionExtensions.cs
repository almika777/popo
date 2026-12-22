using Microsoft.Extensions.DependencyInjection;
using Popo.Portfolio.ClosedSessions;
using Popo.Portfolio.Persistence;
using Popo.Portfolio.Position;
using Popo.Portfolio.Returns;
using Popo.Portfolio.Services;
using Popo.Portfolio.Trades;
using Popo.Storage;

namespace Popo.Portfolio;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoPortfolio(this IServiceCollection services)
    {
        services.AddScoped<PortfolioSelection>();
        services.AddScoped<IPortfolioSelection>(provider => provider.GetRequiredService<PortfolioSelection>());
        services.AddScoped<IPortfoliosProvider, PortfoliosProvider>();
        services.AddScoped<IPortfolioTradesProvider, PortfolioTradesProvider>();
        services.AddScoped<IPortfolioHoldingsProvider, PortfolioHoldingsProvider>();
        services.AddScoped<IPortfolioCouponProvider, PortfolioCouponProvider>();
        services.AddScoped<IPortfolioCurrencyRatesProvider, PortfolioCurrencyRatesProvider>();
        services.AddScoped<IPortfolioMoneyMarketFundsProvider, PortfolioMoneyMarketFundsProvider>();
        services.AddScoped<IPortfolioValuationsProvider, PortfolioValuationsProvider>();
        services.AddScoped<IPortfolioCashFlowsProvider, PortfolioCashFlowsProvider>();
        services.AddScoped<IMoexIndexHistoryStore, MoexIndexHistoryStore>();
        services.AddScoped<IPortfolioBondBenchmarkHistoryProvider, PortfolioBondBenchmarkHistoryProvider>();
        services.AddScoped<IClosedPositionSessionSourceProvider, ClosedPositionSessionSourceProvider>();
        services.AddScoped<IClosedPositionSessionsProvider, ClosedPositionSessionsProvider>();
        services.AddScoped<ClosedPositionSessionsService>();
        services.AddScoped<AllPortfoliosClosedSessionsService>();
        services.AddSingleton<PortfolioReturnCalculator>();
        services.AddSingleton<PortfolioBenchmarkCalculator>();
        services.AddSingleton<PortfolioCurrencyAnalyticsCalculator>();
        services.AddScoped<PortfoliosService>();
        services.AddScoped<IOpenPositionsService, OpenPositionService>();
        services.AddScoped<IPositionBuilderFactory, PositionBuilderFactory>();
        services.AddScoped<OpenPositionReferenceDataLoader>();
        services.AddScoped<IPortfolioPositionsService, PortfolioPositionsService>();
        services.AddScoped<PortfolioCurrencyAnalyticsService>();
        services.AddScoped<PortfolioTradesService>();
        services.AddScoped<MoneyMarketFundsPageService>();
        services.AddScoped<MoneyMarketFundManagementService>();
        services.AddScoped<PortfolioPageService>();
        services.AddScoped<PortfolioBenchmarkService>();
        services.AddScoped<PortfolioDataService>();
        return services;
    }
}
