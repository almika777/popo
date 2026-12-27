using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IBondPriceHistoryStore
{
    Task<Dictionary<(string SecId, string BoardId), DateOnly>> GetLatestDatesAsync(CancellationToken cancellationToken);
    Task InsertAsync(IReadOnlyCollection<MoexHistoryYields> history, CancellationToken cancellationToken);
}
