using Microsoft.Extensions.Logging;
using Popo.MarketData;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class MoexBondSecuritiesSyncService(
    IMoexHttpClient moexHttpClient,
    IMoexBondSecuritiesStore store,
    ILogger<MoexBondSecuritiesSyncService> logger,
    IMarketSyncProgress progressReporter)
    : MarketDataSyncService(logger, progressReporter)
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var payload = await ExecuteWithRetryAsync(
            () => moexHttpClient.GetActiveBondsSecuritiesAsync(ct),
            "получение списка облигаций MOEX", ct);

        var securities = payload.Values.SelectMany(x => x).ToList();
        await ReportProgressAsync(0, securities.Count, "Подготовка торговых параметров", ct);
        await store.UpsertAsync(securities, ct);
        await ReportProgressAsync(securities.Count, securities.Count, "Сохранение торговых параметров", ct);
    }
}
