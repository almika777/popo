using Popo.Portfolio.Models;
using Popo.Recommendations.Models;
using NUnit.Framework;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Popo.Api.Models;
using Popo.Api.Controllers;
using Popo.Portfolio;
using Popo.Portfolio.Returns;
using Popo.MarketData.Statistics;
using System.Reflection;

namespace Popo.Tests;

public sealed class PageApiContractTests
{
    [Test]
    public void MoneyMarketFundsPageResponse_ContainsOnlyFundsTabData()
    {
        var response = new MoneyMarketFundsPageResponse([], []);

        Assert.Multiple(() =>
        {
            Assert.That(response.MoneyMarketFunds, Is.Empty);
            Assert.That(response.MoneyMarketFundOptions, Is.Empty);
            Assert.That(typeof(MoneyMarketFundsPageResponse).GetProperties()
                .Select(property => property.Name), Does.Not.Contain("MoneyMarketFundOperations"));
        });
    }

    [Test]
    public void PortfolioPageResponse_ContainsAllInitialTabData()
    {
        var summary = new PortfolioSummaryRecord(new DateOnly(2026, 9, 18), 100, 80, 20);
        var response = new PortfolioPageResponse([], [], summary);

        Assert.That(response.Summary, Is.SameAs(summary));
    }

    [Test]
    public void PortfolioCurrencyAnalyticsResponseContainsSummarySlicesAndUnvaluedAssets()
    {
        var asOf = new DateOnly(2026, 10, 24);
        var slice = new PortfolioCurrencyAnalyticsSliceResponse("CNY", 1_000, 1);
        var unvalued = new PortfolioCurrencyAnalyticsUnvaluedAssetResponse(
            "position:BOND:TQCB:RUB",
            PortfolioCurrencyAnalyticsAssetKind.Position,
            "Bond",
            "CNY",
            "USD",
            MissingPrice: true,
            MissingRate: false);
        var item = new PortfolioCurrencyAnalyticsItemResponse(
            "position:BOND:TQCB:RUB",
            PortfolioCurrencyAnalyticsAssetKind.Position,
            "Bond",
            "CNY",
            "RUB",
            1_000,
            MissingPrice: false,
            MissingRate: false);
        var response = new PortfolioCurrencyAnalyticsResponse(asOf, 1_000, ["RUB", "CNY"], [slice], [item], [unvalued]);

        Assert.Multiple(() =>
        {
            Assert.That(response.AsOf, Is.EqualTo(asOf));
            Assert.That(response.TotalValueRub, Is.EqualTo(1_000));
            Assert.That(response.AvailableCurrencies, Is.EqualTo(new[] { "RUB", "CNY" }));
            Assert.That(response.Slices.Single(), Is.SameAs(slice));
            Assert.That(response.Items.Single(), Is.SameAs(item));
            Assert.That(response.Items.Single().CurrencyId, Is.EqualTo("CNY"));
            Assert.That(response.UnvaluedAssets.Single(), Is.SameAs(unvalued));
            Assert.That(response.UnvaluedAssets.Single().RateCurrencyId, Is.EqualTo("USD"));
        });
    }

    [Test]
    public void PortfolioController_ExposesCurrencyAnalyticsEndpoint()
    {
        var endpoints = typeof(PortfolioController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetCustomAttributes<HttpMethodAttribute>()
                .SelectMany(attribute => attribute.HttpMethods.Select(httpMethod =>
                    $"{httpMethod} {attribute.Template}")))
            .ToArray();

        Assert.That(endpoints, Does.Contain("POST analytics/currency"));
    }

    [Test]
    public void StatisticsController_ExposesDailyMoversEndpoint()
    {
        var endpoints = typeof(StatisticsController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetCustomAttributes<HttpMethodAttribute>()
                .SelectMany(attribute => attribute.HttpMethods.Select(httpMethod =>
                    $"{httpMethod} {attribute.Template}")))
            .ToArray();

        Assert.That(endpoints, Does.Contain("GET bonds/daily-movers"));
        var queryParameter = typeof(StatisticsController)
            .GetMethod(nameof(StatisticsController.GetDailyBondMovers))!
            .GetParameters()
            .Single(parameter => parameter.GetCustomAttribute<FromQueryAttribute>() is not null);
        Assert.That(queryParameter.ParameterType, Is.EqualTo(typeof(BondDailyStatisticsRequest)));
        var controllerRoute = typeof(StatisticsController).GetCustomAttributes<RouteAttribute>().Single().Template;
        Assert.That($"{controllerRoute}/{endpoints.Single(endpoint => endpoint.StartsWith("GET ", StringComparison.Ordinal)).Split(' ')[1]}",
            Is.EqualTo("api/statistics/bonds/daily-movers"));
        var result = new BondDailyStatisticsResult(new DateOnly(2026, 10, 27), null, [], [], []);
        Assert.Multiple(() =>
        {
            Assert.That(result.Declines, Is.Empty);
            Assert.That(result.Increases, Is.Empty);
            Assert.That(result.Turnovers, Is.Empty);
        });
    }

    [Test]
    public void CashRecommendationsPageResponse_ContainsPresetsAndCurrencyFilters()
    {
        var response = new CashRecommendationsPageResponse([], ["RUB"], ["RUB", "USD"]);

        Assert.Multiple(() =>
        {
            Assert.That(response.Presets, Is.Empty);
            Assert.That(response.TradingCurrencies, Is.EqualTo(new[] { "RUB" }));
            Assert.That(response.FaceUnits, Is.EqualTo(new[] { "RUB", "USD" }));
        });
    }

    [Test]
    public void LiquidityController_ExposesOnlyMoneyMarketFundEndpoints()
    {
        var endpoints = typeof(LiquidityController)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .SelectMany(method => method.GetCustomAttributes<HttpMethodAttribute>()
                .SelectMany(attribute => attribute.HttpMethods.Select(httpMethod =>
                    $"{httpMethod} {attribute.Template}")))
            .ToArray();

        Assert.That(endpoints, Is.EquivalentTo(new[]
        {
            "GET money-market-funds/page",
            "POST money-market-funds",
            "PUT money-market-funds/{id:guid}",
            "DELETE money-market-funds/{id:guid}"
        }));
    }
}
