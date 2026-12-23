using Popo.MarketData;
using System.Collections.Concurrent;
using Popo.MarketData.Contracts.Iss;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexBondUpdateJob(
    IMoexHttpClient moexHttpClient,
    IMoexBondDescriptionsStore store,
    ILogger<MoexBondUpdateJob> logger,
    IInitializationProgressReporter progressReporter)
    : JobBase(logger, progressReporter), IMoexBondUpdateJob
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var moexSecIds = await ExecuteWithRetryAsync(() => LoadSourceAsync(ct), "получение списка бумаг MOEX", ct);
        await ReportProgressAsync(0, moexSecIds.Length, "Получение описаний облигаций", ct);

        var entities = new ConcurrentBag<MoexBondDescription>();
        var failedSecIds = new ConcurrentBag<string>();
        var processed = 0;
        await Parallel.ForEachAsync(moexSecIds, new ParallelOptions { MaxDegreeOfParallelism = 2 }, async (s, token) =>
        {
            try
            {
                var description = await moexHttpClient.GetSecurityDescriptionAsync(s, token);
                entities.Add(description);

                var processedCount = Interlocked.Increment(ref processed);
                if (processedCount % 10 == 0 || processedCount == moexSecIds.Length)
                    await ReportProgressAsync(processedCount, moexSecIds.Length, "Получение описаний облигаций", token);
                logger.LogInformation("Обработано облигаций MOEX: {Processed}/{Total}", processedCount,
                    moexSecIds.Length);
            }
            catch (Exception ex)
            {
                failedSecIds.Add(s);
                var processedCount = Interlocked.Increment(ref processed);
                if (processedCount % 10 == 0 || processedCount == moexSecIds.Length)
                    await ReportProgressAsync(processedCount, moexSecIds.Length, "Получение описаний облигаций", token);
                logger.LogWarning(ex, "MoexBondUpdateJob: не удалось обработать SecId {SecId}", s);
            }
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

public interface IMoexBondUpdateJob : IHangfireJob
{
}
