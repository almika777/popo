using Popo.Core.MarketData;
using Popo.Core;
using Popo.Recommendations;
using NUnit.Framework;

namespace Popo.Tests;

[TestFixture]
public sealed class CashFlowProvidersCashFlowTests
{
    private static readonly DateOnly Settlement = new(2026, 12, 1);
    private static readonly DateOnly Maturity = new(2027, 12, 1);

    [Test]
    public async Task Default_UsesKnownCouponAndRedemption()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 100, 1_000, 10));
        var result = await new DefaultCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000), default);
        AssertFlows(result, (Maturity, 100, BondYieldCashFlowType.Coupon, false), (Maturity, 1_000, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Floater_ProjectsLastKnownCoupon()
    {
        var source = Inputs(
            new(new DateOnly(2026, 12, 1), new DateOnly(2026, 6, 1), 100, 1_000, null),
            new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), null, 1_000, null));
        var result = await new FloaterCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000), default);
        AssertFlows(result, (Maturity, 199.45355191256832, BondYieldCashFlowType.Coupon, true), (Maturity, 1_000, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Default_ProjectsFromLastKnownCouponWhenFutureValueIsMissing()
    {
        var source = Inputs(
            new(new DateOnly(2026, 12, 1), new DateOnly(2026, 6, 1), 100, 1_000, null),
            new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), null, 1_000, null));
        var result = await new DefaultCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000), default);
        AssertFlows(result, (Maturity, 199.45355191256832, BondYieldCashFlowType.Coupon, true), (Maturity, 1_000, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Floater_Q94ProjectsCouponsFromLatestPublishedAmountForEachActualPeriod()
    {
        var settlementDate = new DateOnly(2026, 12, 2);
        var firstDate = new DateOnly(2026, 12, 15);
        var secondDate = new DateOnly(2027, 2, 13);
        var source = new FakeInputs(
        [
            new(new DateOnly(2026, 9, 15), new DateOnly(2026, 6, 16), 38.02, 1_000, null),
            new(firstDate, new DateOnly(2026, 9, 15), null, 1_000, null),
            new(secondDate, firstDate, null, 1_000, null)
        ], [], new Dictionary<string, double>(), "RUB");
        var request = Request(secondDate, 1_000) with { SettlementDate = settlementDate };
        var result = await new FloaterCashFlowProvider(source).GetYieldSchedule(request, default);
        Assert.That(result, Is.Not.Null);
        var coupons = result!.CashFlowDetails.Where(x => x.Type == BondYieldCashFlowType.Coupon).ToArray();
        Assert.That(coupons.Select(x => (x.Date, x.Amount, x.IsProjected)), Is.EqualTo(new[]
        {
            (firstDate, 38.02, true), (secondDate, 25.06813186813187, true)
        }).Using(CashFlowCouponComparer.WithTolerance(1e-8)));
    }

    [Test]
    public async Task Default_UsesExplicitCurrentRateOverPreviousPublishedAmount()
    {
        var paymentDate = new DateOnly(2027, 1, 30);
        var source = Inputs(new(paymentDate, new DateOnly(2026, 11, 30), null, 1_000, 15.1),
            previous: new(new DateOnly(2026, 11, 30), new DateOnly(2026, 9, 2), 100, 1_000, null));
        var result = await new DefaultCashFlowProvider(source).GetYieldSchedule(Request(paymentDate, 1_000), default);
        AssertFlows(result, (paymentDate, 25.235616438356164, BondYieldCashFlowType.Coupon, false),
            (paymentDate, 1_000, BondYieldCashFlowType.Redemption, false));
    }

    [TestCase("Default")]
    [TestCase("Floater")]
    [TestCase("Amortizing")]
    [TestCase("Currency")]
    [TestCase("Fallback")]
    public async Task Providers_UseCurrentRateBeforePreviousPublishedAmount(string providerKind)
    {
        var paymentDate = new DateOnly(2027, 1, 30);
        var source = Inputs(new(paymentDate, new DateOnly(2026, 12, 1), null, 1_000, 15.1),
            previous: new(new DateOnly(2026, 11, 30), new DateOnly(2026, 9, 2), 100, 1_000, null),
            rates: new Dictionary<string, double> { ["USD"] = 90 },
            currency: providerKind is "Currency" or "Fallback" ? "USD" : "RUB");
        var request = Request(paymentDate, 1_000,
            providerKind is "Currency" or "Fallback" ? "USD" : "RUB",
            providerKind is "Currency" or "Fallback" ? "USD" : "RUB");
        ICashFlowProvider provider = providerKind switch
        {
            "Floater" => new FloaterCashFlowProvider(source),
            "Amortizing" => new AmortizingCashFlowProvider(source),
            "Currency" => new CurrencyCashFlowProvider(source),
            "Fallback" => new FallbackCashFlowProvider(source),
            _ => new DefaultCashFlowProvider(source)
        };
        var result = await provider.GetYieldSchedule(request, default);
        Assert.That(result, Is.Not.Null);
        var coupon = result!.CashFlowDetails.Single(x => x.Type == BondYieldCashFlowType.Coupon);
        Assert.That(coupon.Amount, Is.EqualTo(24.82191780821918).Within(1e-8));
    }

    [Test]
    public async Task Floater_UsesPublishedFutureCouponWithoutPriorCoupon()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 100, 1_000, null));
        var result = await new FloaterCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000), default);
        AssertFlows(result, (Maturity, 100, BondYieldCashFlowType.Coupon, false), (Maturity, 1_000, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Amortizing_UsesPartialPrincipalThenReducedRedemption()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 100, 600, 10),
            principal: new(new DateOnly(2027, 6, 1), 400, null, 1_000));
        var result = await new AmortizingCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000), default);
        AssertFlows(result, (new DateOnly(2027, 6, 1), 400, BondYieldCashFlowType.Amortization, false),
            (Maturity, 100, BondYieldCashFlowType.Coupon, false), (Maturity, 600, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Amortizing_ProjectsRateCouponOnReducedFaceAfterPrincipalPayment()
    {
        var principalDate = new DateOnly(2027, 1, 1);
        var couponDate = new DateOnly(2027, 7, 2);
        var source = Inputs(new(couponDate, principalDate, null, 700, 10),
            principal: new(principalDate, 300, null, 1_000));
        var result = await new AmortizingCashFlowProvider(source).GetYieldSchedule(Request(couponDate, 1_000), default);

        Assert.That(result, Is.Not.Null);
        var coupon = result!.CashFlowDetails.Single(x => x.Type == BondYieldCashFlowType.Coupon);
        Assert.That(coupon.Amount, Is.EqualTo(700d * 0.10d * 182d / 365d).Within(1e-10));
        Assert.That(coupon.IsProjected, Is.False);
    }

    [Test]
    public async Task Currency_ConvertsFaceAndCouponAtUsdRate()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 10, 1_000, 10), rates: new Dictionary<string, double> { ["USD"] = 90 }, currency: "USD");
        var result = await new CurrencyCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000, "USD", "RUB"), default);
        Assert.That(result!.FaceValueInSettlementCurrency, Is.EqualTo(90_000));
        AssertFlows(result, (Maturity, 900, BondYieldCashFlowType.Coupon, false), (Maturity, 90_000, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Currency_OfferUsesConvertedKnownCouponAndOfferRedemption()
    {
        var offerDate = new DateOnly(2027, 6, 1);
        var coupon = new BondCouponSource(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 10, 1_000, null);
        var source = Inputs(coupon, rates: new Dictionary<string, double> { ["USD"] = 90 }, currency: "USD");
        var request = Request(offerDate, 1_000, "USD", "RUB") with { YieldDateType = BondYieldDateType.Offer, OfferPricePercent = 95 };
        var result = await new CurrencyCashFlowProvider(source).GetYieldSchedule(request, default);
        Assert.That(result, Is.Not.Null);
        Assert.That(result!.CashFlowDetails[0].Amount, Is.EqualTo(448.7671232876712).Within(1e-8));
        Assert.That(result.CashFlowDetails.Select(x => (x.Date, x.Type, x.IsProjected)), Is.EqualTo(new[]
        {
            (offerDate, BondYieldCashFlowType.Coupon, false),
            (offerDate, BondYieldCashFlowType.Redemption, false)
        }));
    }

    [Test]
    public async Task Fallback_CombinesFxAndAmortization()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 10, 600, 10),
            new(new DateOnly(2026, 12, 1), new DateOnly(2026, 6, 1), 10, 1_000, null),
            new(new DateOnly(2027, 6, 1), 400, null, 1_000), new Dictionary<string, double> { ["USD"] = 90 }, currency: "USD");
        var result = await new FallbackCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000, "USD", "RUB"), default);
        Assert.That(result!.FaceValueInSettlementCurrency, Is.EqualTo(90_000));
        AssertFlows(result, (new DateOnly(2027, 6, 1), 36_000, BondYieldCashFlowType.Amortization, false),
            (Maturity, 900, BondYieldCashFlowType.Coupon, false), (Maturity, 54_000, BondYieldCashFlowType.Redemption, false));
    }

    [Test]
    public async Task Fallback_StructuralForeignBondAllowsExplicitRedemption()
    {
        var maturity = new DateOnly(2027, 12, 1);
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 10, 1_000, 10),
            principal: new(new DateOnly(2027, 12, 1), 1_000, null, 1_000),
            rates: new Dictionary<string, double> { ["USD"] = 90 }, currency: "USD");
        var request = Request(maturity, 1_000, "USD", "RUB") with { RequiresExplicitRedemption = true };
        var result = await new FallbackCashFlowProvider(source).GetYieldSchedule(request, default);
        AssertFlows(result, (maturity, 900, BondYieldCashFlowType.Coupon, false),
            (maturity, 90_000, BondYieldCashFlowType.Amortization, false));
    }

    [Test]
    public async Task Currency_ReturnsNullWhenRequiredRateIsMissing()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 10, 1_000, 10),
            rates: new Dictionary<string, double>(), currency: "USD");
        var result = await new CurrencyCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000, "USD", "RUB"), default);
        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task Default_ReturnsNullWhenCouponCurrencyDoesNotMatchRubleRequest()
    {
        var source = Inputs(new(new DateOnly(2027, 12, 1), new DateOnly(2026, 12, 1), 100, 1_000, 10), currency: "USD");
        var result = await new DefaultCashFlowProvider(source).GetYieldSchedule(Request(Maturity, 1_000), default);
        Assert.That(result, Is.Null);
    }

    private static BondYieldRequest Request(DateOnly maturity, double face, string faceUnit = "RUB", string settlementCurrency = "RUB") =>
        new("SEC", "TQOB", "ISIN", Settlement, maturity, BondYieldDateType.Maturity, face, faceUnit, settlementCurrency, null, true);

    private static void AssertFlows(BondYieldSchedule? schedule, params (DateOnly Date, double Amount, BondYieldCashFlowType Type, bool Projected)[] expected)
    {
        Assert.That(schedule, Is.Not.Null);
        Assert.That(schedule!.CashFlowDetails.Select(x => (x.Date, x.Amount, x.Type, x.IsProjected)), Is.EqualTo(expected));
    }

    private static FakeInputs Inputs(BondCouponSource coupon, BondCouponSource? previous = null,
        BondPrincipalSource? principal = null, IReadOnlyDictionary<string, double>? rates = null, string currency = "RUB") =>
        new(previous is null ? [coupon] : [previous, coupon], principal is null ? [] : [principal], rates ?? new Dictionary<string, double> { ["USD"] = 90 }, currency);

    private sealed class FakeInputs(IReadOnlyCollection<BondCouponSource> coupons, IReadOnlyCollection<BondPrincipalSource> principals,
        IReadOnlyDictionary<string, double> rates, string currency) : ICashFlowInputsProvider
    {
        public Task<IReadOnlyCollection<CurrencyCouponSource>> GetCouponsAsync(string secId, string isin, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<CurrencyCouponSource>>(coupons.Select(x => new CurrencyCouponSource(x, currency)).ToArray());
        public Task<IReadOnlyCollection<CurrencyPrincipalSource>> GetPrincipalsAsync(string secId, string isin, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyCollection<CurrencyPrincipalSource>>(principals.Select(x => new CurrencyPrincipalSource(x, currency)).ToArray());
        public Task<IReadOnlyDictionary<string, double>> GetRatesAsync(DateOnly settlementDate, CancellationToken cancellationToken) => Task.FromResult(rates);
    }

    private sealed class CashFlowCouponComparer(double tolerance) : IEqualityComparer<(DateOnly Date, double Amount, bool IsProjected)>
    {
        public static CashFlowCouponComparer WithTolerance(double tolerance) => new(tolerance);
        public bool Equals((DateOnly Date, double Amount, bool IsProjected) x, (DateOnly Date, double Amount, bool IsProjected) y) =>
            x.Date == y.Date && x.IsProjected == y.IsProjected && Math.Abs(x.Amount - y.Amount) <= tolerance;
        public int GetHashCode((DateOnly Date, double Amount, bool IsProjected) obj) => HashCode.Combine(obj.Date, obj.IsProjected);
    }
}
