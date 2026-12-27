using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class SecUpdateJob(SecSyncService service) : ISecUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface ISecUpdateJob : IHangfireJob
{
}
