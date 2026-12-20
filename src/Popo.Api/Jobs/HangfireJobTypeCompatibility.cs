using Hangfire.Common;

namespace Popo.Api.Jobs;

public static class HangfireJobTypeCompatibility
{
    private static int _isRegistered;

    public static void RegisterLegacyTypeResolver()
    {
        if (Interlocked.Exchange(ref _isRegistered, 1) != 0)
            return;

        var currentResolver = TypeHelper.CurrentTypeResolver;
        TypeHelper.CurrentTypeResolver = typeName => Resolve(typeName, currentResolver);
    }

    public static Type Resolve(string typeName, Func<string, Type> currentResolver)
    {
        var typePart = typeName.Split(',', 2)[0].Trim();
        if (typePart is "Popo.Api.Jobs.Jobs.IRecommendationMonitorDispatcherJob" or
            "Popo.Api.Jobs.Jobs.RecommendationMonitorDispatcherJob" or
            "Popo.Jobs.Jobs.IRecommendationMonitorDispatcherJob" or
            "Popo.Jobs.Jobs.RecommendationMonitorDispatcherJob")
            return typeof(LegacyRecommendationMonitorDispatcherJob);

        if (typePart is "Popo.Api.Jobs.Jobs.IRecommendationMonitorRunJob" or
            "Popo.Api.Jobs.Jobs.RecommendationMonitorRunJob" or
            "Popo.Jobs.Jobs.IRecommendationMonitorRunJob" or
            "Popo.Jobs.Jobs.RecommendationMonitorRunJob")
            return typeof(LegacyRecommendationMonitorRunJob);

        if (!typeName.Contains(", Popo.Jobs", StringComparison.Ordinal))
            return currentResolver(typeName);

        var apiTypeName = typeName
            .Replace("Popo.Jobs.", "Popo.Api.Jobs.", StringComparison.Ordinal)
            .Replace(", Popo.Jobs", ", Popo.Api", StringComparison.Ordinal);
        return currentResolver(apiTypeName);
    }
}
