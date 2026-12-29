using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;
using Popo.Storage.Entities;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class MonitorIssuerExclusionsMigrationTests
{
    [TestCase(null, new int[] { 10, 20 })]
    [TestCase(new int[] { 42 }, new int[] { 42 })]
    [TestCase(new int[0], new int[0])]
    public async Task Migration_PreservesEffectiveIssuerExclusions(int[]? savedExclusions, int[] expected)
    {
        await using var database = await TestDatabase.CreateMigratedAsync();
        await using var db = await database.ContextFactory.CreateDbContextAsync();
        var migrator = db.GetService<IMigrator>();
        var migrations = db.Database.GetMigrations().ToArray();
        var removalIndex = Array.FindIndex(migrations,
            name => name.EndsWith("_RemoveManualRecommendationPresets", StringComparison.Ordinal));
        await migrator.MigrateAsync(migrations[removalIndex - 1]);

        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "InvestmentStrategySettings" SET "ExcludedIssuerIds" = {new[] { 20, 10, 20 }} WHERE "Id" = 1
            """);

        if (savedExclusions is not null)
        {
            db.ExcludedIssuers.Add(new ExcludedIssuersEntity { Id = 1, IssuerIds = savedExclusions });
            await db.SaveChangesAsync();
        }

        await migrator.MigrateAsync();

        var saved = await db.ExcludedIssuers.AsNoTracking().SingleAsync(x => x.Id == 1);
        Assert.That(saved.IssuerIds, Is.EqualTo(expected));
    }
}
