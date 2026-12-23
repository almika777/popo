using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.MarketData.Statistics;
using Popo.Storage.Entities.Moex;
using Popo.MarketData.Persistence;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class BondDailyPriceHistoryProviderTests
{
    [Test]
    public async Task GetLatestTradingDateBeforeAsync_ReturnsPreviousAvailableDate()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var provider = new BondDailyPriceHistoryProvider(database.ContextFactory);
        var before = new DateOnly(2026, 10, 20);
        await AddPricesAsync(database,
            Price("BOND-A", "TQCB", before.AddDays(-2), 100),
            Price("BOND-B", "TQCB", before.AddDays(-1), 100),
            Price("BOND-C", "TQCB", before, 100));

        var result = await provider.GetLatestTradingDateBeforeAsync(before, CancellationToken.None);

        Assert.That(result, Is.EqualTo(before.AddDays(-1)));
    }

    [Test]
    public async Task GetClosingPricesAsync_ProjectsLastTradeCloseAndSkipsMissingClose()
    {
        var a = $"A-{Guid.NewGuid():N}";
        var b = $"B-{Guid.NewGuid():N}";
        var c = $"C-{Guid.NewGuid():N}";
        await using var database = new SharedBondTestData(a, b, c);
        var provider = new BondDailyPriceHistoryProvider(database.ContextFactory);
        var date = new DateOnly(2026, 10, 20);
        await using (var context = await database.ContextFactory.CreateDbContextAsync())
        {
            context.MoexHistoryYieldsEntities.AddRange(
                Price(a, "TQCB", date, 100, 90, "Короткое имя", 12, 1_200_000, "RUB"),
                Price(a, "CETS", date, 99, 89),
                Price(b, "TQCB", date, null, 95),
                Price(c, "TQCB", date.AddDays(-1), 98, 88));
            await context.SaveChangesAsync();
        }

        var result = await provider.GetClosingPricesAsync(date, CancellationToken.None);

        var ownResults = result.Where(x => x.SecId == a || x.SecId == b || x.SecId == c).ToArray();
        Assert.That(ownResults, Has.Length.EqualTo(2));
        Assert.That(ownResults, Is.EquivalentTo(new[]
        {
            new BondDailyPricePoint(a, "TQCB", "Короткое имя", 100, 12, 1_200_000, "RUB"),
            new BondDailyPricePoint(a, "CETS", a, 99)
        }));
    }

    [Test]
    public async Task GetClosingPricesAsync_IncludesIssuerCategoryFromMoexType()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var ofz = $"OFZ-{suffix}";
        var region = $"REGION-{suffix}";
        var municipal = $"MUNICIPAL-{suffix}";
        var corporate = $"CORPORATE-{suffix}";
        var exchange = $"EXCHANGE-{suffix}";
        var other = $"OTHER-{suffix}";
        var securityIds = new[] { ofz, region, municipal, corporate, exchange, other };
        await using var database = new SharedBondTestData(securityIds);
        var provider = new BondDailyPriceHistoryProvider(database.ContextFactory);
        var date = new DateOnly(2026, 10, 20);
        await using (var context = await database.ContextFactory.CreateDbContextAsync())
        {
            context.MoexBonds.AddRange(
                new MoexBondEntity { SecId = ofz, ShortName = "ОФЗ 26200", Type = "ofz_bond" },
                new MoexBondEntity { SecId = region, ShortName = "Областная облигация", Type = "subfederal_bond" },
                new MoexBondEntity { SecId = municipal, ShortName = "Муниципальная облигация", Type = "municipal_bond" },
                new MoexBondEntity { SecId = corporate, ShortName = "Корпоративная облигация", Type = "corporate_bond", EmitterId = 11004 },
                new MoexBondEntity { SecId = exchange, ShortName = "Биржевая облигация", Type = "exchange_bond" },
                new MoexBondEntity { SecId = other, ShortName = "Другая облигация", Type = "unknown_type" });
            context.MoexHistoryYieldsEntities.AddRange(
                Price(ofz, "TQOB", date, 100),
                Price(region, "TQCB", date, 100),
                Price(municipal, "TQCB", date, 100),
                Price(corporate, "TQCB", date, 100),
                Price(exchange, "TQCB", date, 100),
                Price(other, "TQCB", date, 100));
            await context.SaveChangesAsync();
        }

        var result = await provider.GetClosingPricesAsync(date, CancellationToken.None);
        var ownResults = result.Where(x => securityIds.Contains(x.SecId)).ToArray();
        var categories = ownResults.ToDictionary(
            price => price.SecId,
            price => price.IssuerCategory?.ToString());

        Assert.That(categories, Is.EquivalentTo(new Dictionary<string, string?>
        {
            [ofz] = "Government",
            [region] = "Municipal",
            [municipal] = "Municipal",
            [corporate] = "Corporate",
            [exchange] = "Corporate",
            [other] = null
        }));
        Assert.That(ownResults.Single(price => price.SecId == corporate).EmitterId, Is.EqualTo(11004));

        var liveMetadata = await provider.GetSecurityMetadataAsync(
            [ofz, region, municipal, corporate, exchange, other],
            CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(liveMetadata[ofz], Is.EqualTo(new BondDailySecurityMetadata("ОФЗ 26200", BondIssuerCategory.Government)));
            Assert.That(liveMetadata[region], Is.EqualTo(new BondDailySecurityMetadata("Областная облигация", BondIssuerCategory.Municipal)));
            Assert.That(liveMetadata[municipal], Is.EqualTo(new BondDailySecurityMetadata("Муниципальная облигация", BondIssuerCategory.Municipal)));
            Assert.That(liveMetadata[corporate], Is.EqualTo(new BondDailySecurityMetadata("Корпоративная облигация", BondIssuerCategory.Corporate, 11004)));
            Assert.That(liveMetadata[exchange], Is.EqualTo(new BondDailySecurityMetadata("Биржевая облигация", BondIssuerCategory.Corporate)));
            Assert.That(liveMetadata[other], Is.EqualTo(new BondDailySecurityMetadata("Другая облигация", null)));
        });
    }

    private static async Task AddPricesAsync(IsolatedTestDatabase database, params MoexHistoryYieldsEntity[] prices)
    {
        await using var context = await database.ContextFactory.CreateDbContextAsync();
        context.MoexHistoryYieldsEntities.AddRange(prices);
        await context.SaveChangesAsync();
    }

    private static MoexHistoryYieldsEntity Price(
        string secId,
        string boardId,
        DateOnly date,
        double? close,
        double? legalClosePrice = null,
        string? shortName = null,
        double? numTrades = null,
        double? value = null,
        string? currencyId = null) => new()
    {
        SecId = secId,
        BoardId = boardId,
        TradeDate = date,
        Close = close,
        NumTrades = numTrades,
        Value = value,
        CurrencyId = currencyId,
        LegalClosePrice = legalClosePrice,
        ShortName = shortName
    };
}
