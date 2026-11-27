using NUnit.Framework;
using Popo.Core.Portfolio;
using Popo.Storage.Entities;
using Popo.Storage.Entities.Moex;
using Popo.Storage.Providers.Portfolio;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class ClosedPositionSessionSourceProviderTests
{
    [Test]
    public async Task GetAsync_PreservesCouponRecordDate()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var secId = $"BOND-{Guid.NewGuid():N}";
        var tradeDate = new DateOnly(2026, 1, 1);
        var recordDate = new DateOnly(2026, 2, 20);
        var couponDate = new DateOnly(2026, 2, 25);
        await using (var context = await database.ContextFactory.CreateDbContextAsync())
        {
            context.PortfolioTrades.Add(new PortfolioTradeEntity
            {
                Id = Guid.NewGuid(), SecId = secId, BoardId = "TQCB", CurrencyId = "RUB",
                TradeDate = tradeDate, Side = TradeSide.Buy, Quantity = 1, Price = 1_000, FaceValue = 1_000
            });
            context.MoexCouponsEntities.Add(new MoexCouponsEntity
            {
                SecId = secId, Isin = secId, BoardId = "TQCB", StartDate = tradeDate,
                CouponDate = couponDate, RecordDate = recordDate, FaceUnit = "USD",
                InitialFaceValue = 1_000, FaceValue = 1_000, Value = 20
            });
            await context.SaveChangesAsync();
        }

        var result = await new ClosedPositionSessionSourceProvider(database.ContextFactory)
            .GetAsync(new DateOnly(2026, 3, 1), CancellationToken.None);
        var instrument = result.Single(value => value.SecId == secId);

        Assert.That(instrument.Coupons, Has.Count.EqualTo(1));
        Assert.That(instrument.Coupons[0].RecordDate, Is.EqualTo(recordDate));
    }
}
