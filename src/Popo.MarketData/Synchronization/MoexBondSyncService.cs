using Microsoft.Extensions.Logging;
using Popo.MarketData;
using System.Collections.Concurrent;
using Popo.MarketData.Contracts.Iss;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class MoexBondSyncService(
    IMoexHttpClient moexHttpClient,
    IMoexBondDescriptionsStore store,
    ILogger<MoexBondSyncService> logger,
    IMarketSyncProgress progressReporter)
    : MarketDataSyncService(logger, progressReporter)
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var moexSecIds = await ExecuteWithRetryAsync(() => LoadSourceAsync(ct), "получение списка бумаг MOEX", ct);
        await ReportProgressAsync(0, moexSecIds.Length, "Получение описаний облигаций", ct);

        var entities = new ConcurrentBag<MoexBondDescription>();
        var failedSecIds = new ConcurrentBag<string>();
        var processed = 0;
        await Parallel.ForEachAsync(moexSecIds, new ParallelOptions { MaxDegreeOfParallelism = 2, CancellationToken = ct }, async (s, token) =>
        {
            var succeeded = false;
            try
            {
                var description = await moexHttpClient.GetSecurityDescriptionAsync(s, token);
                entities.Add(description);
                succeeded = true;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failedSecIds.Add(s);
                logger.LogWarning(ex, "MoexBondSyncService: не удалось обработать SecId {SecId}", s);
            }

            var processedCount = Interlocked.Increment(ref processed);
            if (processedCount % 10 == 0 || processedCount == moexSecIds.Length)
                await ReportProgressAsync(processedCount, moexSecIds.Length, "Получение описаний облигаций", token);
            if (succeeded)
                logger.LogInformation("Обработано облигаций MOEX: {Processed}/{Total}", processedCount,
                    moexSecIds.Length);
        });

        await store.UpsertAsync(entities.ToArray(), ct);
        await ReportProgressAsync(moexSecIds.Length, moexSecIds.Length, "Сохранение описаний облигаций", ct);
        if (!failedSecIds.IsEmpty)
        {
            throw new InvalidOperationException(
                $"Не удалось синхронизировать описания облигаций MOEX для {failedSecIds.Distinct().Count()} бумаг.");
        }
    }

    private async Task<string[]> LoadSourceAsync(CancellationToken ct)
    {
        var payload = await moexHttpClient.GetActiveBondsSecuritiesAsync(ct);
        return payload.SelectMany(x => x.Value.Select(z => z.SecId)).Distinct().ToArray();
    }
}
