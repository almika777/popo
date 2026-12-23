using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Popo.Core.Initialization;
using Popo.Storage.Providers;

namespace Popo.Storage;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoStorage(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<PopoDbContext>(options =>
            options.UseNpgsql(connectionString).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking), ServiceLifetime.Scoped);
        services.AddScoped<IInitializationStateStore, InitializationStateStore>();
        return services;
    }
}
