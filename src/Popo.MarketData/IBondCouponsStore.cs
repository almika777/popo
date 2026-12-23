using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IBondCouponsStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexBondization.MoexBondCoupons> coupons, CancellationToken cancellationToken);
}
