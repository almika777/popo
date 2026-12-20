using Hangfire;
using Popo.Core.Common;
using Popo.Core.Portfolio.ClosedSessions;
using Popo.Api.Jobs.Jobs;

namespace Popo.Api.Jobs;

public sealed class RecurringJobsScheduler(IRecurringJobManager recurringJobManager)
{
    private const string RetiredPositionRecommendationJobId = "IPositionRecommendationJob";
    private const string RecommendationMonitorDispatcherJobId = "RecommendationMonitorDispatcherJob";

    public void ScheduleAll()
    {
        recurringJobManager.AddOrUpdate<IRecommendationMonitorDispatcherJob>(
            RecommendationMonitorDispatcherJobId,
            "fast",
            job => job.DispatchAsync(CancellationToken.None, null),
            RecommendationMonitorSchedule.CronExpression,
            new RecurringJobOptions { TimeZone = MoscowTime.Zone });
        recurringJobManager.AddOrUpdate<IClosedPositionSessionsJob>(
            nameof(IClosedPositionSessionsJob),
            "fast",
            job => job.UpdateAsync(CancellationToken.None),
            "*/15 * * * *",
            new RecurringJobOptions { TimeZone = MoscowTime.Zone });
        Schedule<IMoexBondUpdateJob>("long");
        Schedule<IMoexBondSecuritiesUpdateJob>("long");
        Schedule<IMoexHistoryPricesUpdateJob>("long");
        Schedule<IMoexIndexHistoryUpdateJob>("long");
        Schedule<IMoexAmortsAndCouponsUpdateJob>("long");
        Schedule<ISecUpdateJob>("fast");
        Schedule<IMoexEmitentUpdateJob>("fast");
        Schedule<IBondRatingUpdateJob>("fast");
        Schedule<ICbrCurrencyRatesUpdateJob>("long");
    }

    public void RemoveAll()
    {
        recurringJobManager.RemoveIfExists(nameof(IClosedPositionSessionsJob));
        recurringJobManager.RemoveIfExists(nameof(IMoexBondUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(IMoexBondSecuritiesUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(IMoexHistoryPricesUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(IMoexIndexHistoryUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(IMoexAmortsAndCouponsUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(ISecUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(IMoexEmitentUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(IBondRatingUpdateJob));
        recurringJobManager.RemoveIfExists(nameof(ICbrCurrencyRatesUpdateJob));
        recurringJobManager.RemoveIfExists(RetiredPositionRecommendationJobId);
        recurringJobManager.RemoveIfExists(RecommendationMonitorDispatcherJobId);
    }

    private void Schedule<T>(string queue) where T : IHangfireJob => recurringJobManager.AddOrUpdate<T>(
        typeof(T).Name,
        queue,
        job => job.UpdateAsync(CancellationToken.None),
        "0 9 * * *",
        new RecurringJobOptions { TimeZone = MoscowTime.Zone });
}
