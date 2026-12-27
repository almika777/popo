using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.Storage;

namespace Popo.Tests;

[TestFixture]
public sealed class ModuleArchitectureTests
{
    private static readonly Dictionary<string, string[]> ProjectDependencies = new(StringComparer.Ordinal)
    {
        ["Popo.Core"] = [],
        ["Popo.Database"] = ["Popo.Core"],
        ["Popo.MarketData"] = ["Popo.Core", "Popo.Database"],
        ["Popo.Portfolio"] = ["Popo.Core", "Popo.Database", "Popo.MarketData"],
        ["Popo.Recommendations"] = ["Popo.Core", "Popo.Database", "Popo.MarketData"],
        ["Popo.HttpClients"] = ["Popo.Core", "Popo.MarketData"]
    };

    private static readonly Dictionary<string, string[]> OwnedSets = new(StringComparer.Ordinal)
    {
        ["Popo.MarketData"] =
        [
            "ActiveSecEntities", "BondRatings", "CurrencyRates", "DailyVolumeStatistics",
            "MoexAmortsEntities", "MoexBondSecurities", "MoexBonds", "MoexCouponsEntities",
            "MoexEmitents", "MoexHistoryYieldsEntities", "MoexIndexHistories"
        ],
        ["Popo.Portfolio"] =
        [
            "ClosedPositionSessions", "MoneyMarketFunds", "PortfolioCashFlows",
            "PortfolioTrades", "PortfolioValuations", "Portfolios"
        ],
        ["Popo.Recommendations"] =
        [
            "ExcludedIssuers", "ExcludedSecurities", "InvestmentStrategySettings",
            "RecommendationMonitorRuns", "RecommendationMonitors"
        ]
    };

    private static readonly Dictionary<string, int> SqlExceptions = new(StringComparer.Ordinal)
    {
        ["Popo.MarketData/Persistence/DailyVolumeStatisticsStore.cs"] = 2,
        ["Popo.Recommendations/Persistence/RecommendationMonitorStore.cs"] = 1
    };

    private static readonly Regex ContextAccess = new(@"\b(?:db|dbContext|context|_context|_db)\s*\.\s*(?<set>\w+)");
    private static readonly Regex SqlAccess = new(@"\.\s*(?:FromSql\w*|ExecuteSql\w*|SqlQuery\w*)\s*\(");
    private static readonly Regex AlternateAccess = new(@"\.\s*Set\s*<");

    [Test]
    public void Projects_ReferenceOnlyAllowedProjects()
    {
        var root = FindRepositoryRoot();
        foreach (var (project, allowed) in ProjectDependencies)
        {
            var projectFile = Path.Combine(root, "src", project, project + ".csproj");
            var references = XDocument.Load(projectFile).Descendants("ProjectReference")
                .Select(reference => ((string?)reference.Attribute("Include") ?? "")
                    .Replace('\\', '/').Split('/').Last())
                .Select(Path.GetFileNameWithoutExtension)
                .ToArray();

            Assert.That(references.Except(allowed), Is.Empty, project);
        }
    }

    [Test]
    public void DbSets_HaveExactlyOneOwner()
    {
        var owners = OwnedSets.Values.SelectMany(sets => sets).Append("InitializationJobStates").ToArray();
        var dbSets = typeof(PopoDbContext).GetProperties()
            .Where(property => property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
            .Select(property => property.Name)
            .ToArray();

        Assert.That(owners.Distinct().Count(), Is.EqualTo(owners.Length), "Повторяющийся владелец DbSet");
        Assert.That(dbSets, Is.EquivalentTo(owners), "Каждый DbSet должен иметь владельца");
    }

    [Test]
    public void Modules_UseOnlyOwnedSets()
    {
        var root = FindRepositoryRoot();
        var allSets = OwnedSets.Values.SelectMany(sets => sets).Append("InitializationJobStates").ToHashSet();
        var violations = new List<string>();

        foreach (var (module, owned) in OwnedSets)
        {
            var directory = Path.Combine(root, "src", module);
            foreach (var file in Directory.EnumerateFiles(directory, "*.cs", SearchOption.AllDirectories)
                         .Where(file => !file.Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin")))
            {
                var key = module + "/" + Path.GetRelativePath(directory, file).Replace('\\', '/');
                var source = File.ReadAllText(file);
                foreach (Match access in ContextAccess.Matches(source))
                {
                    var set = access.Groups["set"].Value;
                    if (allSets.Contains(set) && !owned.Contains(set))
                        violations.Add($"{key}: {access.Value}");
                    if (allSets.Contains(set) && !key.Contains("/Persistence/", StringComparison.Ordinal))
                        violations.Add($"{key}: доступ к DbSet вне Persistence");
                }

                if (AlternateAccess.IsMatch(source))
                    violations.Add($"{key}: доступ через Set<T>()");

                var sqlCount = SqlAccess.Matches(source).Count;
                if (sqlCount != SqlExceptions.GetValueOrDefault(key))
                    violations.Add($"{key}: число SQL-вызовов {sqlCount}");

            }
        }

        Assert.That(violations, Is.Empty, string.Join(Environment.NewLine, violations));
    }

    [Test]
    public void PublicInterfaces_DoNotExposeDatabaseTypes()
    {
        foreach (var module in OwnedSets.Keys)
        {
            var assembly = Assembly.Load(module);
            foreach (var method in assembly.GetExportedTypes().Where(type => type.IsInterface)
                         .SelectMany(type => type.GetMethods()))
            {
                Assert.That(ContainsDatabaseType(method.ReturnType), Is.False, $"{module}: {method}");
                foreach (var parameter in method.GetParameters())
                    Assert.That(ContainsDatabaseType(parameter.ParameterType), Is.False, $"{module}: {method}");
            }
        }
    }

    private static bool ContainsDatabaseType(Type type) =>
        type.Namespace?.StartsWith("Popo.Storage", StringComparison.Ordinal) == true
        || (type.HasElementType && ContainsDatabaseType(type.GetElementType()!))
        || (type.IsGenericType && type.GetGenericArguments().Any(ContainsDatabaseType));

    private static string FindRepositoryRoot([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "..", ".."));
}

