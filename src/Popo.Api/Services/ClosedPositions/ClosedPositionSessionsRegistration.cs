namespace Popo.Api.Services.ClosedPositions;

public static class ClosedPositionSessionsRegistration
{
    public static IServiceCollection AddClosedPositionSessionsApi(this IServiceCollection services)
    {
        services.AddScoped<ClosedPositionSessionsPageService>();
        return services;
    }
}
