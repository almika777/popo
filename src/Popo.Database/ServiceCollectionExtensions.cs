using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Popo.Storage.Initialization;

namespace Popo.Storage;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPopoDatabase(this IServiceCollection services, string connectionString)
    {
        services.AddDbContextFactory<PopoDbContext>(options =>
            options.UseNpgsql(connectionString).UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking), ServiceLifetime.Scoped);
        services.AddScoped<IInitializationJobStateProvider, InitializationJobStateProvider>();
        return services;
    }
}
