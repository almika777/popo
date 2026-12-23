using Popo.MarketData;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class SecUpdateJob(
    IMoexHttpClient moexHttpClient,
    IActiveMarketSecuritiesStore store,
    ILogger<MoexBondUpdateJob> logger,
    IInitializationProgressReporter progressReporter)
    : JobBase(logger, progressReporter), ISecUpdateJob
{
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var secs = await ExecuteWithRetryAsync(
            () => moexHttpClient.GetActiveSecAsync(ct),
            "", ct);

        await ReportProgressAsync(0, secs.Count, "Сохранение активных SEC", ct);
        await store.UpsertAsync(secs, ct);
        await ReportProgressAsync(secs.Count, secs.Count, "Сохранение активных SEC", ct);
    }
}

public interface ISecUpdateJob : IHangfireJob
{
}
