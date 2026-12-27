using Popo.MarketData.Contracts.Iss;

namespace Popo.MarketData;

public interface IMoexIndexHistoryStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexIndexHistory> history, CancellationToken cancellationToken);

    Task<IReadOnlyList<MoexIndexHistory>> GetHistoryAsync(
        string secId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}
