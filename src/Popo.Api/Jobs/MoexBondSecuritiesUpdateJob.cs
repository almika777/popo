using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexBondSecuritiesUpdateJob(MoexBondSecuritiesSyncService service) : IMoexBondSecuritiesUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface IMoexBondSecuritiesUpdateJob : IHangfireJob
{
}
