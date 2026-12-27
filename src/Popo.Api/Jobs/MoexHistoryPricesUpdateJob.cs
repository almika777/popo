using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexHistoryPricesUpdateJob(MoexHistoryPricesSyncService service) : IMoexHistoryPricesUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IMoexHistoryPricesUpdateJob : IHangfireJob
{
}
