using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Logging;
using Popo.Core.Common;
using Popo.Core.Recommendations.Monitoring;

namespace Popo.Jobs.Jobs;

public interface IRecommendationMonitorDispatcherJob
{
    Task DispatchAsync(CancellationToken cancellationToken);
}

public interface IRecommendationMonitorJobEnqueuer
{
    void Enqueue(int monitorId, DateTimeOffset scheduledSlot);
}

public sealed class HangfireRecommendationMonitorJobEnqueuer(IBackgroundJobClient backgroundJobClient)
    : IRecommendationMonitorJobEnqueuer
{
    public void Enqueue(int monitorId, DateTimeOffset scheduledSlot)
    {
        var job = Job.FromExpression<IRecommendationMonitorRunJob>(
            run => run.RunAsync(monitorId, scheduledSlot, CancellationToken.None));
        backgroundJobClient.Create(job, new EnqueuedState("monitor"));
    }
}

public sealed class RecommendationMonitorDispatcherJob(
    IRecommendationMonitorStore monitorStore,
    IRecommendationMonitorJobEnqueuer jobEnqueuer,
    TimeProvider timeProvider,
    ILogger<RecommendationMonitorDispatcherJob> logger) : IRecommendationMonitorDispatcherJob
{
    public async Task DispatchAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (!RecommendationMonitorSchedule.IsWithinWindow(now))
            return;

        var slot = RecommendationMonitorSchedule.GetScheduledSlot(now);
        var monitorIds = await monitorStore.GetActiveMonitorIdsAsync(cancellationToken);
        foreach (var monitorId in monitorIds)
        {
            try
            {
                jobEnqueuer.Enqueue(monitorId, slot);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Не удалось поставить в очередь монитор рекомендаций {MonitorId} для слота {Slot}.", monitorId, slot);
            }
        }
    }
}

public interface IRecommendationMonitorRunJob
{
    Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, CancellationToken cancellationToken);
}

public sealed class RecommendationMonitorRunJob(
    IRecommendationMonitorStore monitorStore,
    IRecommendationMonitorCalculationService calculationService,
    TimeProvider timeProvider,
    ILogger<RecommendationMonitorRunJob> logger) : IRecommendationMonitorRunJob
{
    public async Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, CancellationToken cancellationToken)
    {
        var monitor = await monitorStore.GetMonitorAsync(monitorId, cancellationToken);
        if (monitor is null || !monitor.IsActive || monitor.IsDeleted)
            return;

        var startedAt = timeProvider.GetUtcNow();
        var run = await monitorStore.TryStartRunAsync(monitorId, scheduledSlot, startedAt, cancellationToken);
        if (run is null)
            return;

        try
        {
            var candidates = await calculationService.GetRecommendationsAsync(
                monitor.Settings,
                monitor.MaximumRating,
                cancellationToken);
            await monitorStore.CompleteRunAsync(run.Id, timeProvider.GetUtcNow(), candidates, cancellationToken);
        }
        catch (Exception exception)
        {
            await monitorStore.FailRunAsync(run.Id, timeProvider.GetUtcNow(), exception.Message, CancellationToken.None);
            logger.LogError(exception, "Монитор рекомендаций {MonitorId} завершился ошибкой для слота {Slot}.", monitorId, scheduledSlot);
        }
    }
}
