using Popo.MarketData;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.Storage;

namespace Popo.Tests;

public sealed class PopoSchemaTests
{
    [Test]
    public void Model_contains_required_market_rating_return_and_portfolio_ledger_tables()
    {
        using var context = CreateContext();
        var tables = context.Model.GetEntityTypes().Select(x => x.GetTableName())
            .Where(x => x is not null).ToHashSet(StringComparer.Ordinal);
        Assert.That(tables, Is.EquivalentTo(new[]
        {
            "ActiveSecEntities", "MoexBonds", "MoexBondSecurities", "MoexHistoryYieldsEntities",
            "MoexCouponsEntities", "MoexAmortsEntities", "MoexEmitents", "BondRatings",
            "CurrencyRates", "Portfolios", "PortfolioValuations", "PortfolioCashFlows", "PortfolioTrades",
            "MoneyMarketFunds", "InvestmentStrategySettings", "ExcludedIssuers",
            "ExcludedSecurities", "RecommendationMonitors", "RecommendationMonitorRuns",
            "DailyVolumeStatistics", "InitializationJobStates",
            "ClosedPositionSessions",
            "MoexIndexHistories"
        }));
    }

    [Test]
    public void Recommendation_monitor_runs_have_one_unique_record_per_monitor_and_five_minute_slot()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(Popo.Storage.Entities.RecommendationMonitorRunEntity))!;
        var slotIndex = entity.GetIndexes().Single(index => index.IsUnique);

        Assert.That(slotIndex.Properties.Select(property => property.Name),
            Is.EqualTo(new[] { "MonitorId", "ScheduledSlot" }));
    }

    [Test]
    public void Model_does_not_contain_cash_snapshot_table()
    {
        using var context = CreateContext();
        var tables = context.Model.GetEntityTypes().Select(x => x.GetTableName()).ToHashSet(StringComparer.Ordinal);

        Assert.That(tables, Does.Not.Contain("CashSnapshots"));
        Assert.That(tables, Does.Contain("MoneyMarketFunds"));
        Assert.That(tables, Does.Not.Contain("MoneyMarketFundOperations"));
        Assert.That(tables, Does.Not.Contain("ArchivedMoneyMarketFunds"));
        Assert.That(tables, Does.Not.Contain("ArchivedMoneyMarketFundOperations"));
    }

    [Test]
    public void Model_does_not_contain_position_recommendation_state_table()
    {
        using var context = CreateContext();
        var tables = context.Model.GetEntityTypes().Select(x => x.GetTableName()).ToHashSet(StringComparer.Ordinal);

        Assert.That(tables, Does.Not.Contain("PositionRecommendationStates"));
    }

    [Test]
    public void Currency_rates_have_date_and_currency_composite_primary_key()
    {
        using var context = CreateContext();
        var entity = context.Model.GetEntityTypes().Single(x => x.ClrType.Name == "CurrencyRateEntity");
        Assert.That(entity.FindPrimaryKey()!.Properties.Select(x => x.Name),
            Is.EqualTo(new[] { "RateDate", "CurrencyCode" }));
    }

    [Test]
    public void Portfolio_trade_face_value_has_database_default_of_one_thousand()
    {
        using var context = CreateContext();
        var property = context.Model.FindEntityType(typeof(Popo.Storage.Entities.PortfolioTradeEntity))!
            .FindProperty(nameof(Popo.Storage.Entities.PortfolioTradeEntity.FaceValue))!;

        Assert.That(property.GetDefaultValue(), Is.EqualTo(1_000));
    }

    [Test]
    public void Investment_strategy_settings_store_nominal_and_trading_currency_filters()
    {
        using var context = CreateContext();
        var entity = context.Model.GetEntityTypes()
            .Single(x => x.ClrType.Name == "InvestmentStrategySettingsEntity");

        Assert.Multiple(() =>
        {
            Assert.That(entity.FindProperty("FaceUnit"), Is.Not.Null);
            Assert.That(entity.FindProperty("CurrencyId"), Is.Not.Null);
        });
    }

    [TestCase("Popo.Storage.Entities.Moex.MoexBondSecurityEntity", "SecId", "BoardId")]
    [TestCase("Popo.Storage.Entities.Moex.MoexHistoryYieldsEntity", "TradeDate", "SecId", "BoardId")]
    public void Composite_market_entities_have_expected_primary_key(string entityName, params string[] expected)
    {
        using var context = CreateContext();
        var entity = context.Model.GetEntityTypes().Single(x => x.ClrType.FullName == entityName);
        Assert.That(entity.FindPrimaryKey()!.Properties.Select(x => x.Name), Is.EqualTo(expected));
    }

    private static PopoDbContext CreateContext() => new(new DbContextOptionsBuilder<PopoDbContext>()
        .UseNpgsql("Host=localhost;Database=popo").Options);
}
