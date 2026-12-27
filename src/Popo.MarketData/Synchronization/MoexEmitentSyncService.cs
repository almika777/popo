using Microsoft.Extensions.Logging;
using Popo.MarketData;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class MoexEmitentSyncService(
    IMoexHttpClient moexHttpClient,
    IMoexIssuersStore store,
    ILogger<MoexEmitentSyncService> logger,
    IMarketSyncProgress progressReporter)
    : MarketDataSyncService(logger, progressReporter)
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var emitents = await ExecuteWithRetryAsync(
            () => moexHttpClient.GetAllEmitentDescriptionAsync(ct),
            "получение списка эмитентов MOEX", ct);

        await ReportProgressAsync(0, emitents.Count, "Сохранение эмитентов", ct);
        await store.UpsertAsync(emitents, ct);
        await ReportProgressAsync(emitents.Count, emitents.Count, "Сохранение эмитентов", ct);
    }
}
