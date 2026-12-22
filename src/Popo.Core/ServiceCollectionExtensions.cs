using Microsoft.Extensions.DependencyInjection;
using Popo.Core.Bonds;
using Popo.Core.Statistics;

namespace Popo.Core;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoCore(this IServiceCollection services)
    {
        services.AddScoped<IBondsService, BondsService>();
        services.AddSingleton<BondDailyPriceChangeCalculator>();
        services.AddSingleton<BondDailyTopDeclinesCalculator>();
        services.AddSingleton<BondDailyTopIncreasesCalculator>();
        services.AddSingleton<BondDailyTopTurnoversCalculator>();
        services.AddSingleton<BondDailyChangesCalculator>();
        return services;
    }
}
