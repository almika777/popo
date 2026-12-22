using Popo.Core.Contracts.Iss;

namespace Popo.Portfolio.Returns;

public interface IMoexIndexHistoryStore
{
    Task UpsertAsync(IReadOnlyCollection<MoexIndexHistory> history, CancellationToken cancellationToken);

    Task<IReadOnlyList<MoexIndexHistory>> GetHistoryAsync(
        string secId,
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}
