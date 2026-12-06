using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.Core.Portfolio;
using Popo.Core.Portfolio.ClosedSessions;
using Popo.Core.PortfolioReturns;
using Popo.Storage.Providers.Portfolio;
using Popo.Storage.Providers.PortfolioReturns;

namespace Popo.Storage.Tests;

public sealed class PortfolioIsolationStorageTests
{
    [Test]
    public async Task SameAssetsAndOperations_AreIndependentAcrossPortfolios()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var portfolios = new PortfoliosProvider(database.ContextFactory);
        var second = await portfolios.AddAsync("ИИС", CancellationToken.None);
        Assert.That(second.Id, Is.Not.EqualTo(1));
        var firstFactory = new SelectedFactory(database.ContextFactory, 1);
        var secondFactory = new SelectedFactory(database.ContextFactory, second.Id);
        var firstTrades = new PortfolioTradesProvider(firstFactory);
        var secondTrades = new PortfolioTradesProvider(secondFactory);
        var date = new DateOnly(2026, 12, 1);
        var firstBuy = await firstTrades.AddTradeAsync(new("TEST", "TQCB", "RUB", date, TradeSide.Buy, 10, 98), CancellationToken.None);
        await secondTrades.AddTradeAsync(new("TEST", "TQCB", "RUB", date, TradeSide.Buy, 4, 99), CancellationToken.None);

        Assert.That((await new PortfolioHoldingsProvider(firstFactory).GetHoldingsAsync(date, CancellationToken.None)).Single().Quantity, Is.EqualTo(10));
        Assert.That((await new PortfolioHoldingsProvider(secondFactory).GetHoldingsAsync(date, CancellationToken.None)).Single().Quantity, Is.EqualTo(4));
        Assert.ThrowsAsync<InvalidOperationException>(() => secondTrades.AddTradeAsync(new("TEST", "TQCB", "RUB", date.AddDays(1), TradeSide.Sell, 5, 99), CancellationToken.None));
        Assert.That(await secondTrades.DeleteTradeAsync(firstBuy.Id, CancellationToken.None), Is.False);

        var firstFunds = new PortfolioMoneyMarketFundsProvider(firstFactory);
        var secondFunds = new PortfolioMoneyMarketFundsProvider(secondFactory);
        await firstFunds.AddMoneyMarketFundAsync(new("LQDT", "TQBR", 10, 2), CancellationToken.None);
        await secondFunds.AddMoneyMarketFundAsync(new("LQDT", "TQBR", 20, 3), CancellationToken.None);
        Assert.That((await firstFunds.GetMoneyMarketFundsAsync(CancellationToken.None)).Single().Quantity, Is.EqualTo(10));
        Assert.That((await secondFunds.GetMoneyMarketFundsAsync(CancellationToken.None)).Single().Quantity, Is.EqualTo(20));

        var firstValuations = new PortfolioValuationsProvider(firstFactory);
        var secondValuations = new PortfolioValuationsProvider(secondFactory);
        await firstValuations.AddValuationAsync(date, 100, "", CancellationToken.None);
        await secondValuations.AddValuationAsync(date, 200, "", CancellationToken.None);
        Assert.That((await firstValuations.GetValuationsAsync(CancellationToken.None)).Single().TotalValue, Is.EqualTo(100));
        Assert.That((await secondValuations.GetValuationsAsync(CancellationToken.None)).Single().TotalValue, Is.EqualTo(200));

        var firstCash = new PortfolioCashFlowsProvider(firstFactory);
        var secondCash = new PortfolioCashFlowsProvider(secondFactory);
        await firstCash.AddCashFlowAsync(date, PortfolioCashFlowType.Deposit, 10, "", CancellationToken.None);
        await secondCash.AddCashFlowAsync(date, PortfolioCashFlowType.Deposit, 20, "", CancellationToken.None);
        Assert.That((await firstCash.GetCashFlowsAsync(CancellationToken.None)).Single().Amount, Is.EqualTo(10));
        Assert.That((await secondCash.GetCashFlowsAsync(CancellationToken.None)).Single().Amount, Is.EqualTo(20));
    }

    [Test]
    public async Task ReplacingClosedSessions_DoesNotRemoveAnotherPortfoliosSessions()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var second = await new PortfoliosProvider(database.ContextFactory).AddAsync("Второй", CancellationToken.None);
        var firstSessions = new ClosedPositionSessionsProvider(new SelectedFactory(database.ContextFactory, 1));
        var secondSessions = new ClosedPositionSessionsProvider(new SelectedFactory(database.ContextFactory, second.Id));
        var date = new DateOnly(2026, 12, 1);
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        ClosedPositionSession Session(Guid id) => new(id, "TEST", "TQCB", "RUB", "TEST", date, date.AddDays(1), 1,
            1, 100, 110, 0, 0, 10, 0, 10, 10, 10, true, null, "default", DateTimeOffset.UtcNow);

        await firstSessions.ReplaceAsync([Session(firstId)], CancellationToken.None);
        await secondSessions.ReplaceAsync([Session(secondId)], CancellationToken.None);
        await firstSessions.ReplaceAsync([], CancellationToken.None);

        Assert.That(await firstSessions.GetAsync(CancellationToken.None), Is.Empty);
        Assert.That((await secondSessions.GetAsync(CancellationToken.None)).Select(session => session.Id), Is.EqualTo(new[] { secondId }));
    }

    private sealed class SelectedFactory(IDbContextFactory<PopoDbContext> inner, int id) : IDbContextFactory<PopoDbContext>
    {
        public PopoDbContext CreateDbContext()
        {
            var context = inner.CreateDbContext();
            context.CurrentPortfolioId = id;
            return context;
        }
        public Task<PopoDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(CreateDbContext());
    }
}
