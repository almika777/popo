using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexAmortsAndCouponsUpdateJob(MoexAmortsAndCouponsSyncService service) : IMoexAmortsAndCouponsUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IMoexAmortsAndCouponsUpdateJob : IHangfireJob
{
}
