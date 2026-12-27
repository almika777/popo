using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexBondUpdateJob(MoexBondSyncService service) : IMoexBondUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IMoexBondUpdateJob : IHangfireJob
{
}
