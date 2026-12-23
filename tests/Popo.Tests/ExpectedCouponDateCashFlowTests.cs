using Popo.MarketData;
using NUnit.Framework;
using Popo.MarketData.Bonds;
using Popo.Recommendations;

namespace Popo.Tests;

[TestFixture]
public sealed class ExpectedCouponDateCashFlowTests
{
    [Test]
    public void TryCreateYieldRequest_CarriesExpectedCouponDate()
    {
        var anchor = new DateOnly(2026, 12, 1);
        var security = new BondSecurityDto(
            "SEC", "ISIN", "TQCB", "Корпоративные облигации", "RUB", 1_000d,
            "RUB", 1, "Эмитент", 4, new DateOnly(2026, 8, 20), null,
            new DateOnly(2027, 8, 20))
        {
            NextCouponDate = anchor
        };

        Assert.That(BondAssessmentRules.TryCreateYieldRequest(
            security, new DateOnly(2026, 8, 19), out var request), Is.True);
        Assert.That(request.NextCouponDate, Is.EqualTo(anchor));
    }

    [Test]
    public void TryBuild_KeepsValidScheduleWhenExpectedCouponIsPresent()
    {
        var settlement = new DateOnly(2026, 8, 20);
        var couponDate = new DateOnly(2026, 12, 1);
        var request = new BondYieldRequest(
            "SEC", "TQCB", "ISIN", settlement, new DateOnly(2027, 8, 20),
            BondYieldDateType.Maturity, 1_000d, "RUB", "RUB", null, true)
        {
            NextCouponDate = couponDate
        };

        var schedule = BondYieldCashFlowBuilder.TryBuild(request,
            [new BondCouponSource(couponDate, new DateOnly(2026, 8, 20), 30d, 1_000d, null)], []);

        Assert.That(schedule, Is.Not.Null);
    }

    [Test]
    public void MissingExpectedCouponWithLaterCouponReturnsNull()
    {
        var settlement = new DateOnly(2026, 8, 20);
        var expectedDate = new DateOnly(2026, 12, 1);
        var laterDate = new DateOnly(2027, 3, 1);
        var request = new BondYieldRequest(
            "SEC", "TQCB", "ISIN", settlement, new DateOnly(2027, 8, 20),
            BondYieldDateType.Maturity, 1_000d, "RUB", "RUB", null, true)
        {
            NextCouponDate = expectedDate
        };

        var schedule = BondYieldCashFlowBuilder.TryBuild(request,
            [new BondCouponSource(laterDate, expectedDate, 30d, 1_000d, null)], []);

        Assert.That(schedule, Is.Null);
    }
}
