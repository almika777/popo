using Popo.Core.MarketData;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Popo.Core;
using Popo.Core.Bonds;
using Popo.Storage.Providers.Bonds;
using Popo.Recommendations;
using Popo.Recommendations.Monitoring;
using Popo.Core.Initialization;
using Popo.Core.Statistics;
using Popo.Storage.Providers;
using Popo.Storage.Providers.Ratings;

namespace Popo.Storage;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoStorage(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<PopoDbContext>(options =>
            options.UseNpgsql(connectionString).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking), ServiceLifetime.Scoped);
        services.AddScoped<IBondsProvider, BondsProvider>();
        services.AddScoped<IBondDailyPriceHistoryProvider, BondDailyPriceHistoryProvider>();
        services.AddScoped<Popo.Core.Issuers.IIssuerLogoIssuerProvider, Providers.IssuerLogoIssuerProvider>();
        services.AddScoped<IRatingsProvider, RatingsProvider>();
        services.AddScoped<ICashFlowInputsProvider, CashFlowInputsProvider>();
        services.AddScoped<IHistoryProvider, HistoryProvider>();
        services.AddScoped<DailyVolumeStatisticsStore>();
        services.AddScoped<IInitializationStateStore, InitializationStateStore>();
        return services;
    }
}
