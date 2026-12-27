using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IMoexBondDescriptionsStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexBondDescription> bonds, CancellationToken cancellationToken);
}
