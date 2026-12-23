using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IBondAmortizationsStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexBondization.MoexBondAmortizations> amortizations, CancellationToken cancellationToken);
}
