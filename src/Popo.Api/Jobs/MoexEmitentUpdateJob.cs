using Popo.MarketData;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class MoexEmitentUpdateJob(
    IMoexHttpClient moexHttpClient,
    IMoexIssuersStore store,
    ILogger<MoexBondUpdateJob> logger,
    IInitializationProgressReporter progressReporter)
    : JobBase(logger, progressReporter), IMoexEmitentUpdateJob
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

public interface IMoexEmitentUpdateJob : IHangfireJob
{
}
