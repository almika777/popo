using Microsoft.Extensions.Logging;
using Popo.MarketData;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class BondRatingSyncService(ICbondClient httpClient, IBondRatingsStore store,
        ILogger<BondRatingSyncService> logger,
    IMarketSyncProgress progressReporter) : MarketDataSyncService(logger, progressReporter)
{

    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var ratings = await httpClient.GetRatingsAsync(ct);
        await ReportProgressAsync(0, ratings.Count, "Сохранение кредитных рейтингов", ct);
        if (ratings.Count == 0) return;
        await store.ReplaceAsync(ratings, ct);
        await ReportProgressAsync(ratings.Count, ratings.Count, "Сохранение кредитных рейтингов", ct);
    }
}
