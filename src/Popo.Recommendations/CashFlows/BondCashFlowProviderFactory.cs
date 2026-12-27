using Popo.MarketData.Bonds;

namespace Popo.Recommendations;

public sealed class BondCashFlowProviderFactory
{
    private readonly ICashFlowProvider defaultProvider;
    private readonly ICashFlowProvider floaterProvider;
    private readonly ICashFlowProvider amortizingProvider;
    private readonly ICashFlowProvider currencyProvider;
    private readonly ICashFlowProvider fallbackProvider;

    public BondCashFlowProviderFactory(
        ICashFlowProvider defaultProvider,
        ICashFlowProvider floaterProvider,
        ICashFlowProvider amortizingProvider,
        ICashFlowProvider currencyProvider,
        ICashFlowProvider fallbackProvider)
    {
        this.defaultProvider = defaultProvider;
        this.floaterProvider = floaterProvider;
        this.amortizingProvider = amortizingProvider;
        this.currencyProvider = currencyProvider;
        this.fallbackProvider = fallbackProvider;
    }

    public ICashFlowProvider Create(BondSecurityDto security)
    {
        var type = security.BondType?.Trim() ?? string.Empty;
        var subType = security.BondSubType?.Trim() ?? string.Empty;
        var isFloater = BondCouponClassifier.IsFloater(type, subType);
        var isAmortizing = type.Contains("амортиз", StringComparison.OrdinalIgnoreCase)
            || subType.Contains("амортиз", StringComparison.OrdinalIgnoreCase);
        var faceCurrency = NormalizeCurrency(security.FaceUnit);
        var tradeCurrency = NormalizeCurrency(security.CurrencyId);
        var isRuble = faceCurrency == "RUB" && tradeCurrency == "RUB";

        if (security.RequiresExplicitRedemption) return fallbackProvider;
        if (isFloater && isAmortizing) return fallbackProvider;
        if (isFloater) return isRuble ? floaterProvider : fallbackProvider;
        if (isAmortizing) return isRuble ? amortizingProvider : fallbackProvider;

        if (!IsKnownFixed(type)) return fallbackProvider;
        if (!string.IsNullOrEmpty(subType) && !IsKnownFixed(subType)) return fallbackProvider;
        if (isRuble) return defaultProvider;
        if (faceCurrency is not null && tradeCurrency is not null) return currencyProvider;
        return fallbackProvider;
    }

    private static bool IsKnownFixed(string type) =>
        string.Equals(type, "Облигация с фиксированным (известным) купоном", StringComparison.OrdinalIgnoreCase)
        || string.Equals(type, "Фикс с известным купоном", StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeCurrency(string? currency)
    {
        var value = currency?.Trim();
        if (value is null) return null;
        if (value.Equals("RUB", StringComparison.OrdinalIgnoreCase)
            || value.Equals("SUR", StringComparison.OrdinalIgnoreCase)
            || value.Equals("RUR", StringComparison.OrdinalIgnoreCase)) return "RUB";
        return value.Length > 0 ? value.ToUpperInvariant() : null;
    }
}
