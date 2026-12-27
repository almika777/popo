using Microsoft.Extensions.Logging;
using Popo.MarketData.Contracts.Iss;
using Popo.MarketData;
using System.Collections.Concurrent;
using Popo.MarketData.HttpClients;

namespace Popo.MarketData.Synchronization;

public sealed class MoexAmortsAndCouponsSyncService(
    IMoexHttpClient moexHttpClient,
    IActiveMarketSecuritiesStore securitiesStore,
    IBondAmortizationsStore amortsStore,
    IBondCouponsStore couponsStore,
    ILogger<MoexAmortsAndCouponsSyncService> logger,
    IMarketSyncProgress progressReporter)
    : MarketDataSyncService(logger, progressReporter)
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var activeBonds = (await securitiesStore.GetByBoardsAsync(TradingBoardCurrencies.ByBoardId.Keys, ct))
            .Select(x => x.SecId).ToList();
        await ReportProgressAsync(0, activeBonds.Count, "Загрузка купонов и амортизаций", ct);

        var amorts = new ConcurrentBag<MoexBondization.MoexBondAmortizations>();
        var coupons = new ConcurrentBag<MoexBondization.MoexBondCoupons>();
        var failedSecIds = new ConcurrentBag<string>();
        var processedBonds = 0;
        await Parallel.ForEachAsync(activeBonds, new ParallelOptions()
        {
            MaxDegreeOfParallelism = 5,
            CancellationToken = ct
        }, async (x, ctt) =>
        {
            try
            {
                var bondization = await moexHttpClient.GetFutureAmortsAndCoupons(x, ctt);

                bondization.Amortizations.ForEach(z => amorts.Add(z));
                bondization.Coupons.ForEach(z => coupons.Add(z));
            }
            catch (OperationCanceledException) when (ctt.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                failedSecIds.Add(x);
                logger.LogError(ex, "Ошибка при обработке SecId {SecId}", x);
            }
            finally
            {
                var processed = Interlocked.Increment(ref processedBonds);
                if (!ctt.IsCancellationRequested && (processed % 10 == 0 || processed == activeBonds.Count))
                    await ReportProgressAsync(processed, activeBonds.Count, "Загрузка купонов и амортизаций", ctt);
            }
        });

        var amortsList = amorts.ToList();
        var couponsList = coupons.ToList();

        foreach (var chunk in amortsList.Chunk(BatchSize))
        {
            try
            {
                await amortsStore.UpsertAsync(chunk, ct);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Ошибка при сохранении пачки амортизаций");
                throw;
            }
        }

        foreach (var chunk in couponsList.Chunk(BatchSize))
        {
            try
            {
                await couponsStore.UpsertAsync(chunk, ct);
            }
            catch (Exception e)
            {
                logger.LogError(e, "Ошибка при сохранении пачки купонов");
                throw;
            }
        }
        await ReportProgressAsync(activeBonds.Count, activeBonds.Count, "Сохранение купонов и амортизаций", ct);
        if (!failedSecIds.IsEmpty)
        {
            throw new InvalidOperationException(
                $"Не удалось синхронизировать купоны и амортизации MOEX для {failedSecIds.Distinct().Count()} бумаг.");
        }
    }
}
