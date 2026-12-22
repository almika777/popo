using Popo.Core.MarketData;
using Popo.Core;
using Popo.Recommendations;
using NUnit.Framework;

namespace Popo.Tests;

[TestFixture]
public sealed class CashFlowInputProviderRoutingTests
{
    [TestCase("default", true, false, false)]
    [TestCase("floater", true, false, false)]
    [TestCase("amortizing", true, true, false)]
    [TestCase("currency", true, false, true)]
    [TestCase("fallback", true, true, true)]
    public async Task ProviderRequestsOnlyRequiredInputs(string providerName, bool coupons, bool principals, bool rates)
    {
        var source = new FakeInputs();
        var provider = CreateProvider(providerName, source);
        using var cts = new CancellationTokenSource();
        var request = new BondYieldRequest("SEC", "TQOB", "ISIN", new DateOnly(2026, 12, 1),
            new DateOnly(2027, 12, 1), BondYieldDateType.Maturity, 1_000, "RUB", "RUB", null, true);

        await provider.GetYieldSchedule(request, cts.Token);

        Assert.That(source.CouponCalls, Is.EqualTo(coupons ? 1 : 0));
        Assert.That(source.PrincipalCalls, Is.EqualTo(principals ? 1 : 0));
        Assert.That(source.RateCalls, Is.EqualTo(rates ? 1 : 0));
        foreach (var call in source.SecurityInputs)
        {
            Assert.That(call.SecId, Is.EqualTo("SEC"));
            Assert.That(call.Isin, Is.EqualTo("ISIN"));
            Assert.That(call.Token, Is.EqualTo(cts.Token));
        }
        if (rates)
        {
            Assert.That(source.RateDate, Is.EqualTo(request.SettlementDate));
            Assert.That(source.RateToken, Is.EqualTo(cts.Token));
        }
    }

    private static ICashFlowProvider CreateProvider(string name, ICashFlowInputsProvider source) => name switch
    {
        "default" => new DefaultCashFlowProvider(source),
        "floater" => new FloaterCashFlowProvider(source),
        "amortizing" => new AmortizingCashFlowProvider(source),
        "currency" => new CurrencyCashFlowProvider(source),
        _ => new FallbackCashFlowProvider(source)
    };

    private sealed class FakeInputs : ICashFlowInputsProvider
    {
        private readonly DateOnly _prior = new(2026, 6, 1);
        public int CouponCalls { get; private set; }
        public int PrincipalCalls { get; private set; }
        public int RateCalls { get; private set; }
        public List<(string SecId, string Isin, CancellationToken Token)> SecurityInputs { get; } = [];
        public DateOnly? RateDate { get; private set; }
        public CancellationToken RateToken { get; private set; }

        public Task<IReadOnlyCollection<CurrencyCouponSource>> GetCouponsAsync(string secId, string isin, CancellationToken cancellationToken)
        {
            CouponCalls++;
            SecurityInputs.Add((secId, isin, cancellationToken));
            return Task.FromResult<IReadOnlyCollection<CurrencyCouponSource>>([
                new(new BondCouponSource(new DateOnly(2027, 12, 1), _prior, 100, 1_000, 10), "RUB")]);
        }

        public Task<IReadOnlyCollection<CurrencyPrincipalSource>> GetPrincipalsAsync(string secId, string isin, CancellationToken cancellationToken)
        {
            PrincipalCalls++;
            SecurityInputs.Add((secId, isin, cancellationToken));
            return Task.FromResult<IReadOnlyCollection<CurrencyPrincipalSource>>([
                new(new BondPrincipalSource(new DateOnly(2027, 6, 1), 200, null, 1_000), "RUB")]);
        }

        public Task<IReadOnlyDictionary<string, double>> GetRatesAsync(DateOnly settlementDate, CancellationToken cancellationToken)
        {
            RateCalls++;
            RateDate = settlementDate;
            RateToken = cancellationToken;
            return Task.FromResult<IReadOnlyDictionary<string, double>>(new Dictionary<string, double> { ["USD"] = 90 });
        }
    }
}
