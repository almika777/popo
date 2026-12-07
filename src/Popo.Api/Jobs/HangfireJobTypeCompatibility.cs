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
        if (!typeName.Contains(", Popo.Jobs", StringComparison.Ordinal))
            return currentResolver(typeName);

        var apiTypeName = typeName
            .Replace("Popo.Jobs.", "Popo.Api.Jobs.", StringComparison.Ordinal)
            .Replace(", Popo.Jobs", ", Popo.Api", StringComparison.Ordinal);
        return currentResolver(apiTypeName);
    }
}
