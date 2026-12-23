using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IActiveMarketSecuritiesStore
{
    Task<IReadOnlyList<ActiveMarketSecurity>> GetByBoardsAsync(
        IReadOnlyCollection<string> boardIds, CancellationToken cancellationToken);
    Task UpsertAsync(IReadOnlyCollection<SecDescription> securities, CancellationToken cancellationToken);
}
