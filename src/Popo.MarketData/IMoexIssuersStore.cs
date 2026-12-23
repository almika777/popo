using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IMoexIssuersStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexEmitentDescription> issuers, CancellationToken cancellationToken);
}
