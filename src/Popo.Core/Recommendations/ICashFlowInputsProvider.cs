namespace Popo.Core.Recommendations;

public sealed record CurrencyCouponSource(BondCouponSource Coupon, string Currency);
public sealed record CurrencyPrincipalSource(BondPrincipalSource Principal, string Currency);

public interface ICashFlowInputsProvider
{
    Task<IReadOnlyCollection<CurrencyCouponSource>> GetCouponsAsync(string secId, string isin, CancellationToken cancellationToken);
    Task<IReadOnlyCollection<CurrencyPrincipalSource>> GetPrincipalsAsync(string secId, string isin, CancellationToken cancellationToken);
    Task<IReadOnlyDictionary<string, double>> GetRatesAsync(DateOnly settlementDate, CancellationToken cancellationToken);
}
