using Popo.Core;
using Popo.MarketData.Bonds;
using Popo.Recommendations;
using NUnit.Framework;

namespace Popo.Tests;

[TestFixture]
public sealed class BondCashFlowProviderFactoryTests
{
    [Test]
    public void Create_KnownRubleFixedCoupon_UsesDefaultProvider()
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security("Облигация с фиксированным (известным) купоном", "RUB", "RUB")), Is.SameAs(providers.Default));
    }

    [TestCase("RUB", "SUR")]
    [TestCase("SUR", "RUR")]
    [TestCase("RUR", "RUB")]
    public void Create_RubleCurrencyAliases_UseDefaultProvider(string faceUnit, string currencyId)
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security("Фикс с известным купоном", faceUnit, currencyId)), Is.SameAs(providers.Default));
    }

    [Test]
    public void Create_Floater_UsesFloaterProvider()
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security("Флоатер", "RUB", "RUB")), Is.SameAs(providers.Floater));
    }

    [Test]
    public void Create_Amortizing_UsesAmortizingProvider()
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security("Амортизируемая облигация", "RUB", "RUB")), Is.SameAs(providers.Amortizing));
    }

    [Test]
    public void Create_ForeignCurrency_UsesCurrencyProvider()
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security("Облигация с фиксированным (известным) купоном", "USD", "USD")), Is.SameAs(providers.Currency));
    }

    [TestCase("Амортизируемая облигация", "USD", "USD")]
    [TestCase("Флоатер", "USD", "RUB")]
    [TestCase("Неизвестный тип", "RUB", "RUB")]
    public void Create_CombinedOrUnknownType_UsesSafeFallback(string type, string faceUnit, string currencyId)
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security(type, faceUnit, currencyId)), Is.SameAs(providers.Fallback));
    }

    [Test]
    public void Create_AmortizingFloater_UsesSafeFallback()
    {
        var providers = Providers();
        Assert.That(providers.Factory.Create(Security("Флоатер", "RUB", "RUB") with { BondSubType = "Амортизируемая" }),
            Is.SameAs(providers.Fallback));
    }

    [TestCase("Структурная облигация", "Фикс с известным купоном")]
    [TestCase("Конвертируемая облигация", "Фикс с известным купоном")]
    [TestCase("Флоатер", "Структурная")]
    [TestCase("Неизвестный тип", "Фикс с известным купоном")]
    public void Create_SpecialOrUnknownMainTypeWithFixedSubtype_UsesFallback(string type, string subtype)
    {
        var providers = Providers();
        var security = Security(type, "RUB", "RUB") with { BondSubType = subtype };
        Assert.That(providers.Factory.Create(security), Is.SameAs(providers.Fallback));
    }

    private static (BondCashFlowProviderFactory Factory, FakeProvider Default, FakeProvider Floater,
        FakeProvider Amortizing, FakeProvider Currency, FakeProvider Fallback) Providers()
    {
        var @default = new FakeProvider();
        var floater = new FakeProvider();
        var amortizing = new FakeProvider();
        var currency = new FakeProvider();
        var fallback = new FakeProvider();
        return (new BondCashFlowProviderFactory(@default, floater, amortizing, currency, fallback),
            @default, floater, amortizing, currency, fallback);
    }

    private static BondSecurityDto Security(string type, string faceUnit, string currencyId) => new(
        "SEC", "ISIN", "TQOB", type, faceUnit, 1_000, currencyId, 1, "Issuer", 2,
        null, null, new DateOnly(2030, 1, 1));

    private sealed class FakeProvider : ICashFlowProvider
    {
        public Task<BondYieldSchedule?> GetYieldSchedule(BondYieldRequest request, CancellationToken ct) =>
            Task.FromResult<BondYieldSchedule?>(null);
    }
}
