using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IMoexBondSecuritiesStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexBond> securities, CancellationToken cancellationToken);
}
