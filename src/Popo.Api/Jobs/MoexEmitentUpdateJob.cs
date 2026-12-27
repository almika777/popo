using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexEmitentUpdateJob(MoexEmitentSyncService service) : IMoexEmitentUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IMoexEmitentUpdateJob : IHangfireJob
{
}
