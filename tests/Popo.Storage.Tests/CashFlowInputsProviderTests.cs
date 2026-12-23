using Popo.MarketData.Persistence;
using Popo.Recommendations.Persistence;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.Storage;
using Popo.Storage.Entities;
using Popo.Storage.Entities.Moex;
using Popo.Storage.Providers;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class CashFlowInputsProviderTests
{
    [Test]
    public async Task CashFlows_FilterByBothIdentifiers_AndRatesUseOneLatestSnapshot()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var date = new DateOnly(2026, 6, 1);
        await using (var context = await database.ContextFactory.CreateDbContextAsync())
        {
            context.MoexCouponsEntities.AddRange(
                Coupon("A", "I-A", date.AddDays(10), 25, "USD"),
                Coupon("A", "I-A", date.AddDays(20), null, "USD", faceValue: 0),
                Coupon("A", "OTHER", date.AddDays(30), 90, "RUB"));
            context.MoexAmortsEntities.AddRange(
                Principal("A", "I-A", date.AddDays(15), null, "USD", valuePercent: 10),
                Principal("A", "OTHER", date.AddDays(16), 90, "RUB"));
            context.CurrencyRates.AddRange(
                Rate(date, "USD", 90), Rate(date.AddDays(1), "EUR", 100),
                Rate(date.AddDays(1), "uSd", 95), Rate(date.AddDays(2), "RUB", 1));
            await context.SaveChangesAsync();
        }

        var provider = new CashFlowInputsProvider(database.ContextFactory);
        var coupons = await provider.GetCouponsAsync("A", "I-A", CancellationToken.None);
        var principals = await provider.GetPrincipalsAsync("A", "I-A", CancellationToken.None);
        var rates = await provider.GetRatesAsync(date.AddDays(1), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(coupons.Select(x => x.Coupon.Date), Is.EqualTo(new[] { date.AddDays(10), date.AddDays(20) }));
            Assert.That(coupons.Select(x => x.Currency), Is.All.EqualTo("USD"));
            Assert.That(coupons.Select(x => x.Coupon.Value), Is.EqualTo(new double?[] { 25, null }));
            Assert.That(coupons.Select(x => x.Coupon.FaceValue), Is.EqualTo(new[] { 1_000d, 900d }));
            Assert.That(principals.Select(x => x.Principal.Date), Is.EqualTo(new[] { date.AddDays(15) }));
            Assert.That(principals.Single().Principal.Value, Is.Null);
            Assert.That(principals.Single().Principal.ValuePercent, Is.EqualTo(10));
            Assert.That(rates.Count, Is.EqualTo(2));
            Assert.That(rates["usd"], Is.EqualTo(95));
            Assert.That(rates["EUR"], Is.EqualTo(100));
        });
        await using var verify = await database.ContextFactory.CreateDbContextAsync();
        Assert.That(verify.ChangeTracker.Entries(), Is.Empty);
    }

    [Test]
    public async Task Rates_ReturnEmptyWhenNoSnapshotExists()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        Assert.That(await new CashFlowInputsProvider(database.ContextFactory)
            .GetRatesAsync(new DateOnly(2026, 1, 1), CancellationToken.None), Is.Empty);
    }

    private static MoexCouponsEntity Coupon(string secId, string isin, DateOnly date, double? value, string currency, double faceValue = 1_000) => new()
    {
        SecId = secId, Isin = isin, CouponDate = date, StartDate = date.AddDays(-30), FaceUnit = currency,
        FaceValue = faceValue, InitialFaceValue = 900, Value = value, BoardId = "TQCB"
    };

    private static MoexAmortsEntity Principal(string secId, string isin, DateOnly date, double? value, string currency, double? valuePercent = null) => new()
    {
        SecId = secId, Isin = isin, AmortDate = date, FaceUnit = currency,
        FaceValue = 1_000, InitialFaceValue = 900, Value = value, ValuePercent = valuePercent, BoardId = "TQCB"
    };

    private static CurrencyRateEntity Rate(DateOnly date, string currency, double rate) => new()
    {
        RateDate = date, CurrencyCode = currency, UnitRate = rate, Value = rate, Nominal = 1
    };
}
