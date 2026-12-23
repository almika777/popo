using Popo.MarketData;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexBondSecuritiesUpdateJob(
    IMoexHttpClient moexHttpClient,
    IMoexBondSecuritiesStore store,
    ILogger<MoexBondSecuritiesUpdateJob> logger,
    IInitializationProgressReporter progressReporter)
    : JobBase(logger, progressReporter), IMoexBondSecuritiesUpdateJob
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

public interface IMoexBondSecuritiesUpdateJob : IHangfireJob
{
}
