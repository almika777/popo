using Popo.MarketData;
using Hangfire;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class BondRatingUpdateJob(ICbondClient httpClient, IBondRatingsStore store,
        ILogger<BondRatingUpdateJob> logger,
    IInitializationProgressReporter progressReporter) : JobBase(logger, progressReporter), IBondRatingUpdateJob
{
    [DisableConcurrentExecution(120)]
    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var ratings = await httpClient.GetRatingsAsync(ct);
        await ReportProgressAsync(0, ratings.Count, "Сохранение кредитных рейтингов", ct);
        if (ratings.Count == 0) return;
        await store.ReplaceAsync(ratings, ct);
        await ReportProgressAsync(ratings.Count, ratings.Count, "Сохранение кредитных рейтингов", ct);
    }
}

public interface IBondRatingUpdateJob : IHangfireJob;
