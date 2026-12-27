using Hangfire;
using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class BondRatingUpdateJob(BondRatingSyncService service) : IBondRatingUpdateJob
{
    [DisableConcurrentExecution(120)]
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IBondRatingUpdateJob : IHangfireJob;
