using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Popo.MarketData.Bonds;
using Popo.MarketData.Issuers;
using Popo.MarketData.Persistence;
using Popo.MarketData.Statistics;
using Popo.MarketData.Synchronization;

namespace Popo.MarketData;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoMarketData(this IServiceCollection services)
    {
        MarketDataMapping.Register();
        services.TryAddScoped<IMarketSyncProgress, NullMarketSyncProgress>();
        services.AddScoped<MoexHistoryPricesSyncService>();
        services.AddScoped<MoexAmortsAndCouponsSyncService>();
        services.AddScoped<CbrCurrencyRatesSyncService>();
        services.AddScoped<MoexBondSyncService>();
        services.AddScoped<MoexBondSecuritiesSyncService>();
        services.AddScoped<MoexEmitentSyncService>();
        services.AddScoped<SecSyncService>();
        services.AddScoped<BondRatingSyncService>();
        services.AddScoped<MoexIndexHistorySyncService>();
        services.AddScoped<ICurrencyRatesProvider, CurrencyRatesProvider>();
        services.AddScoped<ICurrencyRateHistoryProvider, CurrencyRateHistoryProvider>();
        services.AddScoped<IBondReferenceDataProvider, BondReferenceDataProvider>();
        services.AddScoped<IBondBenchmarkHistoryProvider, BondBenchmarkHistoryProvider>();
        services.AddScoped<HistoricalBondDailyPriceComparisonCalculator>();
        services.AddScoped<CurrentBondDailyPriceComparisonCalculator>();
        services.AddScoped<BondsStatisticsService>();
        services.AddScoped<StatisticsIncreasesService>();
        services.AddScoped<StatisticsDeclinesService>();
        services.AddScoped<StatisticsTurnoversService>();
        services.AddScoped<IMoexBondDescriptionsStore, MoexBondDescriptionsStore>();
        services.AddScoped<IMoexBondSecuritiesStore, MoexBondSecuritiesStore>();
        services.AddScoped<IActiveMarketSecuritiesStore, ActiveMarketSecuritiesStore>();
        services.AddScoped<IMoexIssuersStore, MoexIssuersStore>();
        services.AddScoped<IBondCouponsStore, BondCouponsStore>();
        services.AddScoped<IBondAmortizationsStore, BondAmortizationsStore>();
        services.AddScoped<IBondPriceHistoryStore, BondPriceHistoryStore>();
        services.AddScoped<ICurrencyRatesStore, CurrencyRatesStore>();
        services.AddScoped<IBondRatingsStore, BondRatingsStore>();
        services.AddScoped<IBondsService, BondsService>();
        services.AddScoped<IBondsProvider, BondsProvider>();
        services.AddScoped<IBondDailyPriceHistoryProvider, BondDailyPriceHistoryProvider>();
        services.AddScoped<IIssuerLogoIssuerProvider, IssuerLogoIssuerProvider>();
        services.AddScoped<IssuerLogoManagementService>();
        services.AddScoped<IRatingsProvider, RatingsProvider>();
        services.AddScoped<ICashFlowInputsProvider, CashFlowInputsProvider>();
        services.AddScoped<IHistoryProvider, HistoryProvider>();
        services.AddScoped<DailyVolumeStatisticsStore>();
        services.AddScoped<IMoexIndexHistoryStore, MoexIndexHistoryStore>();
        services.AddSingleton<BondDailyPriceChangeCalculator>();
        services.AddSingleton<BondDailyTopDeclinesCalculator>();
        services.AddSingleton<BondDailyTopIncreasesCalculator>();
        services.AddSingleton<BondDailyTopTurnoversCalculator>();
        services.AddSingleton<BondDailyChangesCalculator>();
        return services;
    }
}

