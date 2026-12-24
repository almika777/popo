using Popo.MarketData.Contracts.Iss;
using Popo.MarketData;
using Popo.MarketData.Persistence;
using System.Collections.Concurrent;
using System.Threading.Channels;
using Popo.Core.Common;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexHistoryPricesUpdateJob(
    IMoexHttpClient moexHttpClient,
    IActiveMarketSecuritiesStore securitiesStore,
    IBondPriceHistoryStore historyStore,
    ILogger<MoexHistoryPricesUpdateJob> logger,
    DailyVolumeStatisticsStore statisticsStore,
    IInitializationProgressReporter progressReporter)
    : JobBase(logger, progressReporter), IMoexHistoryPricesUpdateJob
{
    private new const int BatchSize = 2000;

    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var activeBonds = await securitiesStore.GetByBoardsAsync(TradingBoardCurrencies.ByBoardId.Keys, ct);
        await ReportProgressAsync(0, activeBonds.Count, "Загрузка истории цен", ct);
        var maxDatesBySecIdBoardId = await historyStore.GetLatestDatesAsync(ct);

        // Канал разгружает пул подключений: пишет строго один поток
        var channel = Channel.CreateBounded<MoexHistoryYields>(new BoundedChannelOptions(10000)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });

        // Потребитель: забирает данные из канала и пишет в Postgres через COPY
        var dbWriterTask = Task.Run(async () =>
        {
            var batch = new List<MoexHistoryYields>(BatchSize);

            try
            {
                await foreach (var item in channel.Reader.ReadAllAsync(ct))
                {
                    batch.Add(item);

                    if (batch.Count >= BatchSize)
                    {
                        await historyStore.InsertAsync(batch, ct);
                        batch.Clear();
                    }
                }

                if (batch.Count > 0)
                {
                    await historyStore.InsertAsync(batch, ct);
                }
            }
            catch (Exception exception)
            {
                channel.Writer.TryComplete(exception);
                throw;
            }
        }, ct);

        var yesterday = MoscowTime.Today.AddDays(-1);
        var failedSecIds = new ConcurrentBag<string>();
        var processedBonds = 0;

        try
        {
            await Parallel.ForEachAsync(activeBonds, new ParallelOptions { MaxDegreeOfParallelism = 2 },
                async (bond, token) =>
                {
                    try
                    {
                        if (maxDatesBySecIdBoardId.TryGetValue((bond.SecId, bond.PrimaryBoardId), out var maxDate) &&
                            maxDate == yesterday)
                            return;

                        var from = maxDate == default ? new DateOnly(2025, 01, 01) : maxDate.AddDays(1);

                        var resBySec = await moexHttpClient
                            .GetBondHistoryPageAsync(bond.SecId, bond.PrimaryBoardId, from: from, ct: token);

                        if (resBySec.Count == 0)
                            return;

                        foreach (var item in resBySec)
                        {
                            await channel.Writer.WriteAsync(item, token);
                        }
                    }
                    catch (OperationCanceledException) when (token.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        failedSecIds.Add(bond.SecId);
                        logger.LogError(ex, "Ошибка при обработке SecId {SecId}", bond.SecId);
                    }
                    finally
                    {
                        var processed = Interlocked.Increment(ref processedBonds);
                        if (processed % 10 == 0 || processed == activeBonds.Count)
                            await ReportProgressAsync(processed, activeBonds.Count, "Загрузка истории цен", token);
                    }
                });
        }
        catch (Exception exception)
        {
            channel.Writer.TryComplete(exception);
            try
            {
                await dbWriterTask;
            }
            catch
            {
                // Preserve the original processing failure.
            }

            throw;
        }

        channel.Writer.TryComplete();
        await dbWriterTask;
        if (!failedSecIds.IsEmpty)
        {
            throw new InvalidOperationException(
                $"Не удалось синхронизировать историю MOEX для {failedSecIds.Distinct().Count()} бумаг.");
        }

        await statisticsStore.RefreshAsync(ct);
        await ReportProgressAsync(activeBonds.Count, activeBonds.Count, "Обновление статистики объёмов", ct);
        logger.LogInformation("Статистика дневных объёмов обновлена после синхронизации истории.");
    }
}

public interface IMoexHistoryPricesUpdateJob : IHangfireJob
{
}
