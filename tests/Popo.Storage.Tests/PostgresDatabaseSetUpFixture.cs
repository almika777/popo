using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using NUnit.Framework;
using Popo.Storage;
using Testcontainers.PostgreSql;

namespace Popo.Storage.Tests;

[SetUpFixture]
public sealed class PostgresDatabaseSetUpFixture
{
    [OneTimeSetUp]
    public Task SetUp() => TestDatabase.StartAsync();

    [OneTimeTearDown]
    public Task TearDown() => TestDatabase.DisposeAsync().AsTask();
}

internal static class TestDatabase
{
    private static PostgreSqlContainer _postgres = null!;

    public static IDbContextFactory<PopoDbContext> ContextFactory { get; private set; } = null!;

    public static async Task<IsolatedTestDatabase> CreateIsolatedAsync(bool noTracking = false)
    {
        var schema = $"test_{Guid.NewGuid():N}";
        var optionsBuilder = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql($"{_postgres.GetConnectionString()};Search Path={schema}");
        if (noTracking)
        {
            optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        }

        var options = optionsBuilder.Options;

        await using var context = new PopoDbContext(options);
        await ExecuteSchemaCommandAsync(context, $"CREATE SCHEMA \"{schema}\"");
        try
        {
            await context.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        }
        catch
        {
            await ExecuteSchemaCommandAsync(context, $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE");
            throw;
        }

        return new IsolatedTestDatabase(schema, options);
    }

    public static async Task<IsolatedTestDatabase> CreateMigratedAsync()
    {
        var schema = $"migration_{Guid.NewGuid():N}";
        var options = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql($"{_postgres.GetConnectionString()};Search Path={schema}")
            .Options;

        await using var context = new PopoDbContext(options);
        await ExecuteSchemaCommandAsync(context, $"CREATE SCHEMA \"{schema}\"");
        try
        {
            await context.Database.MigrateAsync();
        }
        catch
        {
            await ExecuteSchemaCommandAsync(context, $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE");
            throw;
        }

        return new IsolatedTestDatabase(schema, options);
    }

    public static async Task StartAsync()
    {
        _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await _postgres.StartAsync();

        var options = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;
        ContextFactory = new TestDbContextFactory(options);

        await using var context = await ContextFactory.CreateDbContextAsync();
        await context.Database.EnsureCreatedAsync();
    }

    public static ValueTask DisposeAsync()
        => _postgres is null ? ValueTask.CompletedTask : _postgres.DisposeAsync();

    internal static async Task ExecuteSchemaCommandAsync(PopoDbContext context, string commandText)
    {
        await context.Database.OpenConnectionAsync();
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync();
    }

    private sealed class TestDbContextFactory(DbContextOptions<PopoDbContext> options)
        : IDbContextFactory<PopoDbContext>
    {
        public PopoDbContext CreateDbContext() => new(options);

        public Task<PopoDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new PopoDbContext(options));
    }
}

internal sealed class IsolatedTestDatabase(
    string schema,
    DbContextOptions<PopoDbContext> options) : IAsyncDisposable
{
    public IDbContextFactory<PopoDbContext> ContextFactory { get; } = new TestDbContextFactory(options);

    public async ValueTask DisposeAsync()
    {
        await using var context = new PopoDbContext(options);
        await TestDatabase.ExecuteSchemaCommandAsync(context, $"DROP SCHEMA IF EXISTS \"{schema}\" CASCADE");
    }

    private sealed class TestDbContextFactory(DbContextOptions<PopoDbContext> contextOptions)
        : IDbContextFactory<PopoDbContext>
    {
        public PopoDbContext CreateDbContext() => new(contextOptions);

        public Task<PopoDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new PopoDbContext(contextOptions));
    }
}

internal sealed class SharedBondTestData(params string[] securityIds) : IAsyncDisposable
{
    public IDbContextFactory<PopoDbContext> ContextFactory => TestDatabase.ContextFactory;

    public async ValueTask DisposeAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();
        await context.PortfolioTrades.Where(x => securityIds.Contains(x.SecId)).ExecuteDeleteAsync();
        await context.MoexCouponsEntities.Where(x => securityIds.Contains(x.SecId)).ExecuteDeleteAsync();
        await context.MoexHistoryYieldsEntities.Where(x => securityIds.Contains(x.SecId)).ExecuteDeleteAsync();
        await context.MoexBondSecurities.Where(x => securityIds.Contains(x.SecId)).ExecuteDeleteAsync();
        await context.MoexBonds.Where(x => securityIds.Contains(x.SecId)).ExecuteDeleteAsync();
    }
}

internal sealed class SharedPortfolioTestData : IAsyncDisposable
{
    private readonly int _portfolioId;
    public int PortfolioId => _portfolioId;
    public IDbContextFactory<PopoDbContext> ContextFactory { get; }

    private SharedPortfolioTestData(int portfolioId)
    {
        _portfolioId = portfolioId;
        ContextFactory = new PortfolioContextFactory(portfolioId);
    }

    public static async Task<SharedPortfolioTestData> CreateAsync()
    {
        await using var context = await TestDatabase.ContextFactory.CreateDbContextAsync();
        var portfolio = new Popo.Storage.Entities.PortfolioEntity { Name = $"Test {Guid.NewGuid():N}" };
        context.Portfolios.Add(portfolio);
        await context.SaveChangesAsync();
        return new SharedPortfolioTestData(portfolio.Id);
    }

    public async ValueTask DisposeAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();
        await context.ClosedPositionSessions.Where(x => x.PortfolioId == _portfolioId).ExecuteDeleteAsync();
        await context.PortfolioTrades.Where(x => x.PortfolioId == _portfolioId).ExecuteDeleteAsync();
        await context.PortfolioCashFlows.Where(x => x.PortfolioId == _portfolioId).ExecuteDeleteAsync();
        await context.PortfolioValuations.Where(x => x.PortfolioId == _portfolioId).ExecuteDeleteAsync();
        await context.MoneyMarketFunds.Where(x => x.PortfolioId == _portfolioId).ExecuteDeleteAsync();
        await context.Portfolios.Where(x => x.Id == _portfolioId).ExecuteDeleteAsync();
    }

    private sealed class PortfolioContextFactory(int portfolioId) : IDbContextFactory<PopoDbContext>
    {
        public PopoDbContext CreateDbContext()
        {
            var context = TestDatabase.ContextFactory.CreateDbContext();
            context.CurrentPortfolioId = portfolioId;
            return context;
        }

        public Task<PopoDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CreateDbContext());
    }
}

internal sealed class SharedMonitorTestData : IAsyncDisposable
{
    private readonly List<int> _monitorIds = [];
    public IDbContextFactory<PopoDbContext> ContextFactory => TestDatabase.ContextFactory;

    public void Add(int monitorId) => _monitorIds.Add(monitorId);

    public async ValueTask DisposeAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();
        await context.RecommendationMonitorRuns.Where(x => _monitorIds.Contains(x.MonitorId)).ExecuteDeleteAsync();
        await context.RecommendationMonitors.Where(x => _monitorIds.Contains(x.Id)).ExecuteDeleteAsync();
    }
}

internal sealed class SharedCurrencyTestData : IAsyncDisposable
{
    private readonly string _suffix = Guid.NewGuid().ToString("N").ToUpperInvariant();
    public string Usd => $"USD-{_suffix}";
    public string Cny => $"CNY-{_suffix}";
    public string Eur => $"EUR-{_suffix}";
    public IDbContextFactory<PopoDbContext> ContextFactory => TestDatabase.ContextFactory;

    public async ValueTask DisposeAsync()
    {
        await using var context = await ContextFactory.CreateDbContextAsync();
        var codes = new[] { Usd, Cny, Eur };
        await context.CurrencyRates.Where(x => codes.Contains(x.CurrencyCode)).ExecuteDeleteAsync();
    }
}
