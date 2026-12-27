using Popo.MarketData;
using Microsoft.Extensions.Logging;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class MoexIndexHistorySyncService(
    IMoexHttpClient moexHttpClient,
    IMoexIndexHistoryStore indexHistoryStore,
    ILogger<MoexIndexHistorySyncService> logger,
    IMarketSyncProgress progressReporter)
    : MarketDataSyncService(logger, progressReporter)
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        await ReportProgressAsync(0, 1, "Загрузка истории индекса и торговых цен LQDT", ct);

        var history = await moexHttpClient.GetLqdtIndexHistoryAsync(ct);
        if (history.Count == 0)
        {
            throw new InvalidOperationException("MOEX не вернул историю LQDT и LQDTM.");
        }

        if (history.Any(x => x.SecId is not ("LQDT" or "LQDTM")))
        {
            throw new InvalidOperationException("MOEX вернул историю постороннего инструмента при загрузке LQDT.");
        }

        if (!history.Any(x => string.Equals(x.SecId, "LQDT", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("MOEX не вернул торговые цены LQDT.");
        }

        if (!history.Any(x => string.Equals(x.SecId, "LQDTM", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("MOEX не вернул историю расчётного индекса LQDTM.");
        }

        await indexHistoryStore.UpsertAsync(history, ct);
        await ReportProgressAsync(1, 1, "История LQDT сохранена", ct);
        logger.LogInformation("Сохранено {Count} дневных значений LQDT и LQDTM.", history.Count);
    }
}
