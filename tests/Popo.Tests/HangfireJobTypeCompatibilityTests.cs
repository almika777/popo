using Hangfire.Common;
using NUnit.Framework;
using Popo.Api.Jobs;
using Popo.Api.Jobs.Jobs;

namespace Popo.Tests;

[TestFixture]
public sealed class HangfireJobTypeCompatibilityTests
{
    [TestCase("Popo.Api.Jobs.Jobs.IRecommendationMonitorRunJob, Popo.Api")]
    [TestCase("Popo.Jobs.Jobs.IRecommendationMonitorRunJob, Popo.Jobs")]
    public void Resolve_OldMonitorWorker_HasPersistedMethodSignature(string typeName)
    {
        var resolved = HangfireJobTypeCompatibility.Resolve(typeName, TypeHelper.DefaultTypeResolver);
        Assert.That(resolved, Is.EqualTo(typeof(LegacyRecommendationMonitorRunJob)));
        Assert.That(resolved.GetMethod("RunAsync", [typeof(int), typeof(DateTimeOffset), typeof(CancellationToken)]), Is.Not.Null);
    }

    [TestCase("Popo.Api.Jobs.Jobs.IRecommendationMonitorDispatcherJob, Popo.Api")]
    [TestCase("Popo.Jobs.Jobs.IRecommendationMonitorDispatcherJob, Popo.Jobs")]
    public void Resolve_OldDispatcher_HasPersistedMethodSignature(string typeName)
    {
        var resolved = HangfireJobTypeCompatibility.Resolve(typeName, TypeHelper.DefaultTypeResolver);
        Assert.That(resolved, Is.EqualTo(typeof(LegacyRecommendationMonitorDispatcherJob)));
        Assert.That(resolved.GetMethod("DispatchAsync", [typeof(CancellationToken)]), Is.Not.Null);
    }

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
