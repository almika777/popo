using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;
using Popo.Storage;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class PortfolioMoneyMarketFundMigrationTests
{
    [Test]
    public async Task Migration_FoldsLegacyOperationsAndPreservesArchiveAcrossRollbackAndReapply()
    {
        await using var database = await TestDatabase.CreateMigratedAsync();
        await using var db = await database.ContextFactory.CreateDbContextAsync();
        var migrator = db.GetService<IMigrator>();
        var baselineMigration = db.Database.GetMigrations().Single(
            x => x.EndsWith("_RemoveCashSnapshots", StringComparison.Ordinal));
        await migrator.MigrateAsync(baselineMigration);

        var fundId = Guid.NewGuid();
        var unchangedFundId = Guid.NewGuid();
        await InsertLegacyFundAsync(db, fundId, "LQDT", "TQBR", 100, 10);
        await InsertLegacyFundAsync(db, unchangedFundId, "TMON", "TQBR", 20, 100);
        var buyOperationId = Guid.NewGuid();
        await InsertLegacyOperationAsync(db, buyOperationId, "LQDT", new DateOnly(2026, 1, 2), 0, 20, 15, 5);
        await InsertLegacyOperationAsync(db, Guid.NewGuid(), "LQDT", new DateOnly(2026, 1, 3), 1, 10, 12, 1);

        await migrator.MigrateAsync();
        db.ChangeTracker.Clear();

        var migratedFunds = await db.MoneyMarketFunds.AsNoTracking().ToDictionaryAsync(x => x.Id);
        Assert.Multiple(() =>
        {
            Assert.That(migratedFunds[fundId].Quantity, Is.EqualTo(110));
            Assert.That(migratedFunds[fundId].AveragePrice, Is.EqualTo(10.875).Within(0.000001));
            Assert.That(migratedFunds[unchangedFundId].Quantity, Is.EqualTo(20));
            Assert.That(migratedFunds[unchangedFundId].AveragePrice, Is.EqualTo(100));
        });
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFunds"), Is.EqualTo(2));
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFundOperations"), Is.EqualTo(2));
        Assert.That(await ReadDoubleAsync(db,
            "SELECT \"Quantity\" FROM \"ArchivedMoneyMarketFunds\" WHERE \"Id\" = @id", fundId), Is.EqualTo(100));
        Assert.That(await ReadDoubleAsync(db,
            "SELECT \"Commission\" FROM \"ArchivedMoneyMarketFundOperations\" WHERE \"Id\" = @id", buyOperationId), Is.EqualTo(5));

        await migrator.MigrateAsync(baselineMigration);
        db.ChangeTracker.Clear();
        var rolledBackFund = await ReadLegacyFundAsync(db, fundId);
        Assert.That(rolledBackFund, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(rolledBackFund!.Value.Quantity, Is.EqualTo(100));
            Assert.That(rolledBackFund.Value.AveragePrice, Is.EqualTo(10));
        });
        Assert.That(await ReadCountAsync(db, "MoneyMarketFundOperations"), Is.EqualTo(2));

        await migrator.MigrateAsync();
        db.ChangeTracker.Clear();
        var reappliedFund = await db.MoneyMarketFunds.AsNoTracking().SingleAsync(x => x.Id == fundId);

        Assert.Multiple(() =>
        {
            Assert.That(reappliedFund.Quantity, Is.EqualTo(110));
            Assert.That(reappliedFund.AveragePrice, Is.EqualTo(10.875).Within(0.000001));
        });
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFunds"), Is.EqualTo(2));
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFundOperations"), Is.EqualTo(2));
    }

    [Test]
    public async Task Migration_ReappliesAfterFundIsRecreatedWithSameBusinessKey()
    {
        await using var database = await TestDatabase.CreateMigratedAsync();
        await using var db = await database.ContextFactory.CreateDbContextAsync();
        var migrator = db.GetService<IMigrator>();
        var baselineMigration = db.Database.GetMigrations().Single(
            x => x.EndsWith("_RemoveCashSnapshots", StringComparison.Ordinal));
        await migrator.MigrateAsync(baselineMigration);

        var originalFundId = Guid.NewGuid();
        await InsertLegacyFundAsync(db, originalFundId, "LQDT", "TQBR", 100, 10);
        await InsertLegacyOperationAsync(
            db, Guid.NewGuid(), "LQDT", new DateOnly(2026, 1, 2), 0, 10, 15, 5);

        await migrator.MigrateAsync();
        await migrator.MigrateAsync(baselineMigration);
        db.ChangeTracker.Clear();

        await DeleteLegacyFundAsync(db, originalFundId);
        var replacementFundId = Guid.NewGuid();
        await InsertLegacyFundAsync(db, replacementFundId, "LQDT", "TQBR", 200, 20);

        await migrator.MigrateAsync();
        db.ChangeTracker.Clear();

        var migratedReplacement = await db.MoneyMarketFunds.AsNoTracking()
            .SingleAsync(x => x.Id == replacementFundId);
        Assert.Multiple(() =>
        {
            Assert.That(migratedReplacement.Quantity, Is.EqualTo(210));
            Assert.That(migratedReplacement.AveragePrice, Is.EqualTo(19.785714285714285).Within(0.000001));
        });
        var migratedReplacementQuantity = migratedReplacement.Quantity;
        var migratedReplacementAveragePrice = migratedReplacement.AveragePrice;
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFunds"), Is.EqualTo(1));
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFundOperations"), Is.EqualTo(1));
        Assert.That(await ReadDoubleAsync(db,
            "SELECT \"Quantity\" FROM \"ArchivedMoneyMarketFunds\" WHERE \"Id\" = @id", originalFundId),
            Is.EqualTo(100));

        await migrator.MigrateAsync(baselineMigration);
        db.ChangeTracker.Clear();
        var rolledBackReplacement = await ReadLegacyFundAsync(db, replacementFundId);
        Assert.That(rolledBackReplacement, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(rolledBackReplacement!.Value.Quantity, Is.EqualTo(migratedReplacementQuantity));
            Assert.That(rolledBackReplacement.Value.AveragePrice, Is.EqualTo(migratedReplacementAveragePrice));
        });
        Assert.That(await ReadCountAsync(db, "MoneyMarketFundOperations"), Is.Zero);

        await migrator.MigrateAsync();
        db.ChangeTracker.Clear();
        var reappliedReplacement = await db.MoneyMarketFunds.AsNoTracking()
            .SingleAsync(x => x.Id == replacementFundId);
        Assert.Multiple(() =>
        {
            Assert.That(reappliedReplacement.Quantity, Is.EqualTo(migratedReplacementQuantity));
            Assert.That(reappliedReplacement.AveragePrice, Is.EqualTo(migratedReplacementAveragePrice));
        });
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFunds"), Is.EqualTo(1));
        Assert.That(await ReadCountAsync(db, "ArchivedMoneyMarketFundOperations"), Is.EqualTo(1));
    }

    private static Task<int> InsertLegacyOperationAsync(
        PopoDbContext db,
        Guid id,
        string secId,
        DateOnly date,
        int side,
        double quantity,
        double price,
        double commission) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MoneyMarketFundOperations"
                ("Id", "SecId", "Date", "Side", "Quantity", "Price", "Commission")
            VALUES
                ({id}, {secId}, {date}, {side}, {quantity}, {price}, {commission})
            """);

    private static Task<int> InsertLegacyFundAsync(
        PopoDbContext db,
        Guid id,
        string secId,
        string boardId,
        double quantity,
        double averagePrice) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "MoneyMarketFunds" ("Id", "SecId", "BoardId", "Quantity", "AveragePrice")
            VALUES ({id}, {secId}, {boardId}, {quantity}, {averagePrice})
            """);

    private static Task<int> DeleteLegacyFundAsync(PopoDbContext db, Guid id) =>
        db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM \"MoneyMarketFunds\" WHERE \"Id\" = {id}");

    private static async Task<(double Quantity, double AveragePrice)?> ReadLegacyFundAsync(
        PopoDbContext db,
        Guid id)
    {
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT \"Quantity\", \"AveragePrice\" FROM \"MoneyMarketFunds\" WHERE \"Id\" = @id";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "id";
        parameter.Value = id;
        command.Parameters.Add(parameter);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync()
            ? (reader.GetDouble(0), reader.GetDouble(1))
            : null;
    }

    private static async Task<int> ReadCountAsync(PopoDbContext db, string tableName)
    {
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM \"{tableName}\"";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private static async Task<double> ReadDoubleAsync(PopoDbContext db, string query, Guid id)
    {
        await db.Database.OpenConnectionAsync();
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = query;
        var parameter = command.CreateParameter();
        parameter.ParameterName = "id";
        parameter.Value = id;
        command.Parameters.Add(parameter);
        return Convert.ToDouble(await command.ExecuteScalarAsync());
    }
}
