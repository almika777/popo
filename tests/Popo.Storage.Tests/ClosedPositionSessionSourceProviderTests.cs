using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Portfolio;
using Popo.Storage.Entities;
using Popo.Storage.Entities.Moex;
using Popo.Portfolio.Persistence;
using Popo.MarketData.Persistence;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class ClosedPositionSessionSourceProviderTests
{
    [Test]
    public async Task GetAsync_PreservesCouponRecordDate()
    {
        var secId = $"BOND-{Guid.NewGuid():N}";
        await using var database = new SharedBondTestData(secId);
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

        var result = await new ClosedPositionSessionSourceProvider(database.ContextFactory,
            new Popo.MarketData.Persistence.BondReferenceDataProvider(database.ContextFactory),
            new Popo.MarketData.Persistence.CurrencyRateHistoryProvider(database.ContextFactory))
            .GetAsync(new DateOnly(2026, 3, 1), CancellationToken.None);
        var instrument = result.Single(value => value.SecId == secId);

        Assert.That(instrument.Coupons, Has.Count.EqualTo(1));
        Assert.That(instrument.Coupons[0].RecordDate, Is.EqualTo(recordDate));
    }

    [Test]
    public async Task MarketReferences_ReadFromTheSameSnapshot()
    {
        var secId = $"BOND-{Guid.NewGuid():N}";
        await using var database = new SharedBondTestData(secId);
        var provider = new BondReferenceDataProvider(database.ContextFactory);
        var date = new DateOnly(2026, 3, 1);
        await using var snapshot = await DatabaseReadSnapshot.CreateAsync(database.ContextFactory, CancellationToken.None);

        var before = await provider.GetReferencesAsync([secId], date, snapshot, CancellationToken.None);
        Assert.That(before.Coupons, Is.Empty);

        await using (var context = await database.ContextFactory.CreateDbContextAsync())
        {
            context.MoexCouponsEntities.Add(new MoexCouponsEntity
            {
                SecId = secId, Isin = secId, BoardId = "TQCB", StartDate = date.AddDays(-30),
                CouponDate = date, FaceUnit = "RUB", InitialFaceValue = 1_000, FaceValue = 1_000
            });
            await context.SaveChangesAsync();
        }

        var during = await provider.GetReferencesAsync([secId], date, snapshot, CancellationToken.None);
        Assert.That(during.Coupons, Is.Empty);
        await snapshot.CommitAsync(CancellationToken.None);

        var after = await provider.GetCouponScheduleAsync([secId], date, CancellationToken.None);
        Assert.That(after, Has.Count.EqualTo(1));
    }
}


