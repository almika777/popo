using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexIndexHistoryUpdateJob(MoexIndexHistorySyncService service) : IMoexIndexHistoryUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IMoexIndexHistoryUpdateJob : IHangfireJob;
