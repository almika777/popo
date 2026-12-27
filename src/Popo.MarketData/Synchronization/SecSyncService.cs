using Microsoft.Extensions.Logging;
using Popo.MarketData;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class SecSyncService(
    IMoexHttpClient moexHttpClient,
    IActiveMarketSecuritiesStore store,
    ILogger<SecSyncService> logger,
    IMarketSyncProgress progressReporter)
    : MarketDataSyncService(logger, progressReporter)
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var secs = await ExecuteWithRetryAsync(
            () => moexHttpClient.GetActiveSecAsync(ct),
            "получение активных бумаг MOEX", ct);

        await ReportProgressAsync(0, secs.Count, "Сохранение активных SEC", ct);
        await store.UpsertAsync(secs, ct);
        await ReportProgressAsync(secs.Count, secs.Count, "Сохранение активных SEC", ct);
    }
}
