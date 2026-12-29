using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Popo.Monitoring;
using Popo.Monitoring.Persistence;
using Popo.Storage;

namespace Popo.Tests;

[TestFixture]
public sealed class MonitoringArchitectureTests
{
    [Test]
    public void Assemblies_DoNotDependOnHostOrLegacyStorage()
    {
        var monitoring = typeof(RecommendationMonitorFilter).Assembly;
        var database = typeof(PopoDbContext).Assembly;
        var references = monitoring.GetReferencedAssemblies().Select(x => x.Name!).ToArray();
        var databaseReferences = database.GetReferencedAssemblies().Select(x => x.Name).ToArray();

        Assert.That(references, Does.Not.Contain("Popo.Api"));
        Assert.That(references, Does.Not.Contain("Popo.Storage"));
        Assert.That(references.Where(name => name.StartsWith("Hangfire", StringComparison.Ordinal)
            || name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)), Is.Empty);
        Assert.That(databaseReferences, Does.Not.Contain("Popo.Monitoring"));
        Assert.That(databaseReferences, Does.Not.Contain("Popo.Api"));
    }

    [Test]
    public void Persistence_UsesOnlyMonitoringSets()
    {
        var root = FindRepositoryRoot();
        var directory = Path.Combine(root, "src", "Popo.Monitoring");
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "ExcludedIssuers", "ExcludedSecurities", "RecommendationMonitors",
            "RecommendationMonitorRuns", "Database", "SaveChanges", "SaveChangesAsync", "Attach", "Entry"
        };

        foreach (var file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                     .Where(x => !x.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin")))
        {
            var source = File.ReadAllText(file);
            var accesses = Regex.Matches(source, @"\b(?:db|dbContext|context)\.(\w+)");
            foreach (Match access in accesses)
                Assert.That(allowed.Contains(access.Groups[1].Value), Is.True, $"{file}: {access.Value}");

            Assert.That(source, Does.Not.Match(@"\.Set\s*<|\.ExecuteSql|\.SqlQuery"), file);
            if (source.Contains(".FromSql", StringComparison.Ordinal))
                Assert.That(source, Does.Contain("db.RecommendationMonitors"), file);
        }
    }

    [Test]
    public void Persistence_ImplementationsAreInternal()
    {
        var implementationNamespace = typeof(RecommendationMonitorStore).Namespace + ".";
        var exposed = typeof(RecommendationMonitorStore).Assembly.GetExportedTypes()
            .Where(type => type.FullName!.StartsWith(implementationNamespace, StringComparison.Ordinal));

        Assert.That(exposed, Is.Empty);
    }

    [Test]
    public void PublicInterfaces_DoNotExposeDatabaseEntities()
    {
        var assembly = typeof(RecommendationMonitorFilter).Assembly;
        foreach (var method in assembly.GetExportedTypes().Where(x => x.IsInterface).SelectMany(x => x.GetMethods()))
        {
            Assert.That(ContainsEntity(method.ReturnType), Is.False, method.ToString());
            foreach (var parameter in method.GetParameters())
                Assert.That(ContainsEntity(parameter.ParameterType), Is.False, method.ToString());
        }
    }

    private static bool ContainsEntity(Type type) =>
        type.Namespace?.StartsWith("Popo.Storage.Entities", StringComparison.Ordinal) == true ||
        (type.HasElementType && ContainsEntity(type.GetElementType()!)) ||
        (type.IsGenericType && type.GetGenericArguments().Any(ContainsEntity));

    private static string FindRepositoryRoot([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
}
