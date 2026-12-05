using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Popo.Storage;
using Popo.Storage.Entities;
using Popo.Storage.Migrations;

namespace Popo.Tests;

public sealed class PortfolioIsolationModelTests
{
    [TestCase(typeof(PortfolioTradeEntity))]
    [TestCase(typeof(PortfolioCashFlowEntity))]
    [TestCase(typeof(PortfolioValuationEntity))]
    [TestCase(typeof(MoneyMarketFundEntity))]
    [TestCase(typeof(ClosedPositionSessionEntity))]
    public void PortfolioData_HasPortfolioOwnershipAndQueryFilter(Type entityType)
    {
        var options = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var context = new PopoDbContext(options);
        var entity = context.Model.FindEntityType(entityType);

        Assert.That(entity, Is.Not.Null);
        Assert.That(entity!.FindProperty("PortfolioId"), Is.Not.Null);
        Assert.That(entity.GetDeclaredQueryFilters(), Is.Not.Empty);
    }

    [TestCase(typeof(PortfolioValuationEntity), "Date")]
    [TestCase(typeof(MoneyMarketFundEntity), "SecId", "BoardId")]
    public void UniquePortfolioData_AllowsSameValueInDifferentPortfolios(Type entityType, params string[] fields)
    {
        var options = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var context = new PopoDbContext(options);
        var indexes = context.Model.FindEntityType(entityType)!.GetIndexes().Where(index => index.IsUnique);
        var expected = new[] { "PortfolioId" }.Concat(fields).ToArray();

        Assert.That(indexes.Any(index => index.Properties.Select(property => property.Name).SequenceEqual(expected)), Is.True);
    }

    [Test]
    public void NewTrade_BelongsToTheSelectedPortfolio()
    {
        var interceptor = new StopBeforeDatabaseInterceptor();
        var options = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .AddInterceptors(interceptor)
            .Options;
        using var context = new PopoDbContext(options) { CurrentPortfolioId = 2 };
        var trade = new PortfolioTradeEntity { Id = Guid.NewGuid() };
        context.PortfolioTrades.Add(trade);

        Assert.Throws<OperationCanceledException>(() => context.SaveChanges());
        Assert.That(trade.PortfolioId, Is.EqualTo(2));
    }

    [Test]
    public async Task ContextFactory_UsesPortfolioSelectedInItsOwnScope()
    {
        var selectionType = typeof(PopoDbContext).Assembly.GetType("Popo.Storage.PortfolioSelection");
        Assert.That(selectionType, Is.Not.Null);
        var services = new ServiceCollection();
        services.AddPopoStorage("Host=localhost;Database=unused;Username=unused;Password=unused");
        using var provider = services.BuildServiceProvider();
        using var first = provider.CreateScope();
        using var second = provider.CreateScope();
        var selection = first.ServiceProvider.GetRequiredService(selectionType!);
        selectionType!.GetProperty("Id")!.SetValue(selection, 2);

        await using var firstContext = await first.ServiceProvider.GetRequiredService<IDbContextFactory<PopoDbContext>>().CreateDbContextAsync();
        await using var secondContext = await second.ServiceProvider.GetRequiredService<IDbContextFactory<PopoDbContext>>().CreateDbContextAsync();
        Assert.That(firstContext.CurrentPortfolioId, Is.EqualTo(2));
        Assert.That(secondContext.CurrentPortfolioId, Is.EqualTo(1));
        Assert.That(firstContext.PortfolioTrades.ToQueryString(), Does.Contain("CurrentPortfolioId='2'"));
        Assert.That(secondContext.PortfolioTrades.ToQueryString(), Does.Contain("CurrentPortfolioId='1'"));
    }

    [TestCase(typeof(PortfolioTradeEntity))]
    [TestCase(typeof(PortfolioCashFlowEntity))]
    [TestCase(typeof(PortfolioValuationEntity))]
    [TestCase(typeof(MoneyMarketFundEntity))]
    [TestCase(typeof(ClosedPositionSessionEntity))]
    public void PortfolioData_ReferencesSeededDefaultPortfolio(Type entityType)
    {
        var options = new DbContextOptionsBuilder<PopoDbContext>()
            .UseNpgsql("Host=localhost;Database=unused;Username=unused;Password=unused")
            .Options;
        using var context = new PopoDbContext(options);
        var model = context.GetService<IDesignTimeModel>().Model;
        var portfolio = model.FindEntityType("Popo.Storage.Entities.PortfolioEntity");
        Assert.That(portfolio, Is.Not.Null);
        Assert.That(portfolio!.GetSeedData().Any(data => (int)data["Id"]! == 1), Is.True);
        var dataEntity = model.FindEntityType(entityType)!;
        Assert.That(dataEntity.GetForeignKeys().Any(key => key.PrincipalEntityType == portfolio && key.Properties.Single().Name == "PortfolioId"), Is.True);
        Assert.That(dataEntity.FindProperty("PortfolioId")!.GetDefaultValue(), Is.EqualTo(1));
    }

    [Test]
    public void Migration_AssignsExistingRecordsToTheDefaultPortfolio()
    {
        var operations = new AddPortfolios().UpOperations;
        var tables = new[] { "PortfolioTrades", "PortfolioCashFlows", "PortfolioValuations", "MoneyMarketFunds", "ClosedPositionSessions" };
        foreach (var table in tables)
        {
            var column = operations.OfType<AddColumnOperation>().Single(operation => operation.Table == table && operation.Name == "PortfolioId");
            Assert.That(column.DefaultValue, Is.EqualTo(1), table);
            Assert.That(column.IsNullable, Is.False, table);
        }
        Assert.That(operations.OfType<InsertDataOperation>().Any(operation => operation.Table == "Portfolios" && Equals(operation.Values[0, 0], 1)), Is.True);
    }

    private sealed class StopBeforeDatabaseInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
            => throw new OperationCanceledException();
    }
}
