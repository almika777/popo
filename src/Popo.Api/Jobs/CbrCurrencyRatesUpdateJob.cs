using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Jobs;

public sealed class CbrCurrencyRatesUpdateJob(CbrCurrencyRatesSyncService service) : ICbrCurrencyRatesUpdateJob
{
    public Task UpdateAsync(CancellationToken ct = default) => service.UpdateAsync(ct);
}

public interface ICbrCurrencyRatesUpdateJob : IHangfireJob
{
}
