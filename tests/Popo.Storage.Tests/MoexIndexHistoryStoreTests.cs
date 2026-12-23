using Popo.MarketData.Persistence;
using Popo.Portfolio.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using NUnit.Framework;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage.Providers;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class MoexIndexHistoryStoreTests
{
    [Test]
    public async Task Upsert_updates_existing_index_date_and_keeps_other_dates_and_indexes()
    {
        var index = $"IDX_{Guid.NewGuid():N}";
        var otherIndex = $"IDX_{Guid.NewGuid():N}";
        var store = new MoexIndexHistoryStore(new NoTrackingContextFactory(TestDatabase.ContextFactory));
        var firstDate = new DateOnly(2022, 7, 22);
        var nextDate = new DateOnly(2022, 7, 25);
        try
        {
            await store.UpsertAsync(
            [
                Point(index, firstDate, 1.0000),
                Point(index, nextDate, 1.0001),
                Point(otherIndex, firstDate, 100)
            ], CancellationToken.None);
            await store.UpsertAsync(
            [
                Point(index, firstDate, 1.0002)
            ], CancellationToken.None);

            var lqdt = await store.GetHistoryAsync(index, firstDate, nextDate, CancellationToken.None);
            var other = await store.GetHistoryAsync(otherIndex, firstDate, firstDate, CancellationToken.None);

            Assert.Multiple(() =>
            {
                Assert.That(lqdt, Has.Count.EqualTo(2));
                Assert.That(lqdt.Select(x => x.TradeDate), Is.EqualTo(new DateOnly?[] { firstDate, nextDate }));
                Assert.That(lqdt[0].Close, Is.EqualTo(1.0002d));
                Assert.That(other, Has.Count.EqualTo(1));
                Assert.That(other[0].Close, Is.EqualTo(100d));
            });
        }
        finally
        {
            await CleanAsync(index, otherIndex);
        }
    }

    [Test]
    public async Task GetHistory_returns_only_requested_index_and_inclusive_date_range_in_order()
    {
        var index = $"IDX_{Guid.NewGuid():N}";
        var otherIndex = $"IDX_{Guid.NewGuid():N}";
        var store = new MoexIndexHistoryStore(TestDatabase.ContextFactory);
        var dates = new[]
        {
            new DateOnly(2022, 7, 22),
            new DateOnly(2022, 7, 25),
            new DateOnly(2022, 7, 26)
        };
        try
        {
            await store.UpsertAsync(
            [
                Point(index, dates[2], 1.0002),
                Point(otherIndex, dates[1], 100),
                Point(index, dates[0], 1.0000),
                Point(index, dates[1], 1.0001)
            ], CancellationToken.None);

            var result = await store.GetHistoryAsync(index, dates[1], dates[2], CancellationToken.None);

            Assert.That(result.Select(x => x.TradeDate), Is.EqualTo(new DateOnly?[] { dates[1], dates[2] }));
            Assert.That(result.Select(x => x.Close), Is.EqualTo(new double?[] { 1.0001d, 1.0002d }));
        }
        finally
        {
            await CleanAsync(index, otherIndex);
        }
    }

    [Test]
    public async Task Migration_creates_index_history_table()
    {
        await using var database = await TestDatabase.CreateMigratedAsync();
        await using var context = await database.ContextFactory.CreateDbContextAsync();

        var tableExists = await context.Database.SqlQueryRaw<bool>("""
            SELECT EXISTS (
                SELECT 1
                FROM information_schema.tables
                WHERE table_schema = current_schema()
                  AND table_name = 'MoexIndexHistories'
            ) AS "Value"
            """).SingleAsync();

        Assert.That(tableExists, Is.True);
    }

    private static MoexIndexHistory Point(string secId, DateOnly tradeDate, double close) => new()
    {
        SecId = secId,
        TradeDate = tradeDate,
        Close = close
    };

    private static async Task CleanAsync(string index, string otherIndex)
    {
        await using var context = await TestDatabase.ContextFactory.CreateDbContextAsync();
        await context.MoexIndexHistories.Where(x => x.SecId == index || x.SecId == otherIndex).ExecuteDeleteAsync();
    }

    private sealed class NoTrackingContextFactory(IDbContextFactory<Popo.Storage.PopoDbContext> inner)
        : IDbContextFactory<Popo.Storage.PopoDbContext>
    {
        public Popo.Storage.PopoDbContext CreateDbContext()
        {
            var context = inner.CreateDbContext();
            context.ChangeTracker.QueryTrackingBehavior = QueryTrackingBehavior.NoTracking;
            return context;
        }

        public Task<Popo.Storage.PopoDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}
