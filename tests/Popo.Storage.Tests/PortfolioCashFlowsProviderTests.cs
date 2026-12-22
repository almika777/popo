using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio.Returns;
using Popo.Portfolio.Persistence;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class PortfolioCashFlowsProviderTests
{
    private SharedPortfolioTestData _database = null!;
    private PortfolioCashFlowsProvider _provider = null!;

    [SetUp]
    public async Task OneTimeSetUp()
    {
        _database = await SharedPortfolioTestData.CreateAsync();
        _provider = new PortfolioCashFlowsProvider(_database.ContextFactory);
    }

    [TearDown]
    public ValueTask OneTimeTearDown() => _database.DisposeAsync();

    [Test]
    public async Task CashFlow_PreservesTypeAndAmount()
    {
        var created = await _provider.AddCashFlowAsync(
            new DateOnly(2026, 1, 10),
            PortfolioCashFlowType.Deposit,
            25_000,
            "deposit",
            CancellationToken.None);

        var stored = (await _provider.GetCashFlowsAsync(CancellationToken.None))
            .Single(x => x.Id == created.Id);

        Assert.That(stored, Is.Not.Null);
        Assert.That(stored!.Type, Is.EqualTo(PortfolioCashFlowType.Deposit));
        Assert.That(stored.Amount, Is.EqualTo(25_000));
        Assert.That(await _provider.DeleteCashFlowAsync(created.Id, CancellationToken.None), Is.True);
    }
}
