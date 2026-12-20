using NUnit.Framework;
using Popo.Core.PortfolioReturns;
using Popo.Storage.Providers.PortfolioReturns;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class PortfolioValuationsProviderTests
{
    private SharedPortfolioTestData _database = null!;
    private PortfolioValuationsProvider _provider = null!;

    [SetUp]
    public async Task OneTimeSetUp()
    {
        _database = await SharedPortfolioTestData.CreateAsync();
        _provider = new PortfolioValuationsProvider(_database.ContextFactory);
    }

    [TearDown]
    public ValueTask OneTimeTearDown() => _database.DisposeAsync();

    [Test]
    public async Task Valuation_CanBeCreatedUpdatedAndDeleted()
    {
        var created = await _provider.AddValuationAsync(
            new DateOnly(2026, 1, 1),
            100_000,
            "start",
            CancellationToken.None);

        Assert.That((await _provider.GetValuationsAsync(CancellationToken.None)).Single(x => x.Id == created.Id).TotalValue,
            Is.EqualTo(100_000));

        Assert.That(await _provider.UpdateValuationAsync(
            created.Id,
            new DateOnly(2026, 1, 2),
            101_000,
            "updated",
            CancellationToken.None), Is.True);
        Assert.That((await _provider.GetValuationsAsync(CancellationToken.None))
            .Single(x => x.Id == created.Id).TotalValue, Is.EqualTo(101_000));
        Assert.That(await _provider.DeleteValuationAsync(created.Id, CancellationToken.None), Is.True);
        Assert.That(await _provider.GetValuationsAsync(CancellationToken.None), Is.Empty);
    }
}
