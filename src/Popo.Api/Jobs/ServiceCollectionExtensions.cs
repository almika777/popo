using Popo.Recommendations.Jobs;
using Hangfire;
using Hangfire.PostgreSql;
using Popo.Storage;
using Popo.Api.Jobs.Initialization;
using Popo.Api.Jobs.Jobs;
using Popo.Portfolio.ClosedSessions;
using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs;

public static class ApiJobsServiceCollectionExtensions
{
    public static IServiceCollection AddPopoBackgroundJobs(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        HangfireJobTypeCompatibility.RegisterLegacyTypeResolver();
        var connectionString = configuration.GetPopoConnectionString();
        services.AddHangfire(hangfire => hangfire
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseFilter(new RecommendationMonitorManualTriggerFilter())
            .UsePostgreSqlStorage(storage => storage.UseNpgsqlConnection(connectionString)));
        services.AddHangfireServer(options =>
        {
            options.Queues = ["fast", "default"];
            options.WorkerCount = 1;
        });
        services.AddHangfireServer(options =>
        {
            options.Queues = ["long"];
            options.WorkerCount = 1;
        });
        services.AddHangfireServer(options =>
        {
            options.Queues = ["monitor"];
            options.WorkerCount = Math.Clamp(Environment.ProcessorCount, 2, 8);
        });

        services.AddScoped<IMoexBondUpdateJob, MoexBondUpdateJob>();
        services.AddScoped<IMoexBondSecuritiesUpdateJob, MoexBondSecuritiesUpdateJob>();
        services.AddScoped<IMoexHistoryPricesUpdateJob, MoexHistoryPricesUpdateJob>();
        services.AddScoped<IMoexIndexHistoryUpdateJob, MoexIndexHistoryUpdateJob>();
        services.AddScoped<IMoexAmortsAndCouponsUpdateJob, MoexAmortsAndCouponsUpdateJob>();
        services.AddScoped<ISecUpdateJob, SecUpdateJob>();
        services.AddScoped<IMoexEmitentUpdateJob, MoexEmitentUpdateJob>();
        services.AddScoped<IBondRatingUpdateJob, BondRatingUpdateJob>();
        services.AddScoped<ICbrCurrencyRatesUpdateJob, CbrCurrencyRatesUpdateJob>();
        services.AddScoped<IClosedPositionSessionsJob, ClosedPositionSessionsJob>();
        services.AddScoped<IRecommendationMonitorDispatcherJob, RecommendationMonitorDispatcherJob>();
        services.AddScoped<IRecommendationMonitorRunJob, RecommendationMonitorRunJob>();
        services.AddScoped<LegacyRecommendationMonitorRunJob>();
        services.AddScoped<IRecommendationMonitorJobEnqueuer, HangfireRecommendationMonitorJobEnqueuer>();
        services.AddSingleton<RecurringJobsScheduler>();
        services.AddScoped<InitializationExecutionContext>();
        services.AddScoped<IInitializationProgressReporter, InitializationProgressReporter>();
        services.AddScoped<IMarketSyncProgress>(provider => provider.GetRequiredService<IInitializationProgressReporter>());
        services.AddHostedService<InitializationBootstrapService>();
        return services;
    }
}
