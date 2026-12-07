using Hangfire.Common;
using NUnit.Framework;
using Popo.Api.Jobs;
using Popo.Api.Jobs.Jobs;

namespace Popo.Tests;

[TestFixture]
public sealed class HangfireJobTypeCompatibilityTests
{
    [Test]
    public void Resolve_MapsJobsPersistedByTheRemovedAssemblyToApiTypes()
    {
        var currentTypeName = TypeHelper.SimpleAssemblyTypeSerializer(typeof(IRecommendationMonitorRunJob));
        var legacyTypeName = currentTypeName
            .Replace("Popo.Api.Jobs.Jobs.", "Popo.Jobs.Jobs.", StringComparison.Ordinal)
            .Replace(", Popo.Api", ", Popo.Jobs", StringComparison.Ordinal);

        var resolved = HangfireJobTypeCompatibility.Resolve(legacyTypeName, TypeHelper.DefaultTypeResolver);

        Assert.That(resolved, Is.EqualTo(typeof(IRecommendationMonitorRunJob)));
    }
}
