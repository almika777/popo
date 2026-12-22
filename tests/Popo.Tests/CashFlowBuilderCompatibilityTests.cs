using Popo.Core.MarketData;
using Popo.Recommendations;
using NUnit.Framework;

namespace Popo.Tests;

[TestFixture]
public sealed class CashFlowBuilderCompatibilityTests
{
    private static readonly DateOnly Settlement = new(2026, 1, 1);
    private static readonly DateOnly CouponDate = new(2027, 1, 1);

    [Test]
    public void DefaultBuilder_MatchesOriginalOnBoundaryCases()
    {
        var known = new BondCouponSource(CouponDate, Settlement, 100, 1_000, null);
        var cases = new (BondYieldRequest Request, BondCouponSource[] Coupons, BondPrincipalSource[] Principals)[]
        {
            (Request(CouponDate), [known], []),
            (Request(CouponDate), [known, new(CouponDate.AddYears(1), CouponDate, null, 1_000, null)], []),
            (Request(CouponDate), [new(CouponDate, Settlement, null, 1_000, 10)], []),
            (Request(CouponDate), [new(Settlement, Settlement.AddMonths(-6), 100, 1_000, null), known], []),
            (Request(CouponDate), [], []),
            (Request(CouponDate, BondYieldDateType.Offer), [new(CouponDate.AddMonths(6), Settlement, 100, 1_000, null)], []),
            (Request(CouponDate), [new(CouponDate, Settlement, 0, 1_000, null)], []),
            (Request(CouponDate) with { RequiresExplicitRedemption = true }, [known], []),
            (Request(CouponDate) with { RequiresExplicitRedemption = true }, [known], [])
        };

        foreach (var item in cases)
            AssertEquivalent(BondYieldCashFlowBuilder.TryBuild(item.Request, item.Coupons, item.Principals),
                DefaultBondYieldScheduleBuilder.BuildPrepared(item.Request, item.Coupons));
    }

    [Test]
    public void AmortizingBuilder_MatchesOriginalOnBoundaryCases()
    {
        var coupon = new BondCouponSource(CouponDate, Settlement, 100, 600, null);
        var cases = new (BondYieldRequest Request, BondCouponSource[] Coupons, BondPrincipalSource[] Principals)[]
        {
            (Request(CouponDate), [coupon], [new(CouponDate.AddMonths(-6), 400, null, 1_000)]),
            (Request(CouponDate), [coupon], []),
            (Request(CouponDate), [coupon], [new(CouponDate.AddMonths(-6), 1_000, null, 1_000)]),
            (Request(CouponDate), [], [new(CouponDate.AddMonths(-6), 400, null, 1_000)]),
            (Request(CouponDate), [coupon], [new(CouponDate, 100, null, 1_000)]),
            (Request(CouponDate) with { RequiresExplicitRedemption = true }, [coupon], [new(CouponDate, 1_000, null, 1_000)])
        };
        foreach (var item in cases)
            AssertEquivalent(BondYieldCashFlowBuilder.TryBuild(item.Request, item.Coupons, item.Principals),
                AmortizingBondYieldScheduleBuilder.BuildPrepared(item.Request, item.Coupons, item.Principals));
    }

    [Test]
    public void FloaterBuilder_MatchesOriginalOnCouponOnlyCases()
    {
        var known = new BondCouponSource(CouponDate, Settlement, 100, 1_000, null);
        var cases = new BondCouponSource[][]
        {
            [known],
            [known, new(CouponDate.AddYears(1), CouponDate, null, 1_000, null)],
            [new(CouponDate, Settlement, null, 1_000, 10)],
            [new(Settlement, Settlement.AddMonths(-6), 100, 1_000, null), known],
            [],
            [new(CouponDate.AddMonths(6), Settlement, 100, 1_000, null)],
            [new(CouponDate, Settlement, 0, 1_000, null)]
        };
        foreach (var coupons in cases)
        {
            var request = Request(coupons.Any(x => x.Date > CouponDate) ? CouponDate.AddMonths(3) : CouponDate,
                coupons.Any(x => x.Date > CouponDate) ? BondYieldDateType.Offer : BondYieldDateType.Maturity);
            var original = BondYieldCashFlowBuilder.TryBuild(request, coupons, []);
            var inputs = coupons.Select(x => new CurrencyCouponSource(x, "RUB")).ToArray();
            var split = FloaterBondYieldScheduleBuilder.TryBuild(request, inputs);
            AssertEquivalent(original, split);
        }
    }

    private static BondYieldRequest Request(DateOnly yield, BondYieldDateType type = BondYieldDateType.Maturity) =>
        new("SEC", "TQOB", "ISIN", Settlement, yield, type, 1_000, "RUB", "RUB", type == BondYieldDateType.Offer ? 99 : null, true);

    private static void AssertEquivalent(BondYieldSchedule? expected, BondYieldSchedule? actual)
    {
        Assert.That(actual is null, Is.EqualTo(expected is null));
        if (expected is null) return;
        Assert.That(actual!.YieldDate, Is.EqualTo(expected.YieldDate));
        Assert.That(actual.FaceValueInSettlementCurrency, Is.EqualTo(expected.FaceValueInSettlementCurrency).Within(1e-8));
        Assert.That(actual.CashFlowDetails.Count, Is.EqualTo(expected.CashFlowDetails.Count));
        for (var i = 0; i < expected.CashFlowDetails.Count; i++)
        {
            var left = expected.CashFlowDetails[i];
            var right = actual.CashFlowDetails[i];
            Assert.That(right.Date, Is.EqualTo(left.Date));
            Assert.That(right.Amount, Is.EqualTo(left.Amount).Within(1e-8));
            Assert.That(right.Type, Is.EqualTo(left.Type));
            Assert.That(right.IsProjected, Is.EqualTo(left.IsProjected));
        }
    }
}
