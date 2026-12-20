using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;
using Popo.Api.Jobs.Jobs;
using Popo.Core.Recommendations.Monitoring;

namespace Popo.Api.Jobs;

public interface IRecommendationMonitorDispatcherJob
{
    Task DispatchAsync(CancellationToken cancellationToken, PerformContext? performContext = null);
}

public interface IRecommendationMonitorJobEnqueuer
{
    void Enqueue(int monitorId, DateTimeOffset scheduledSlot, bool isManual);
}

public sealed class HangfireRecommendationMonitorJobEnqueuer(IBackgroundJobClient backgroundJobClient)
    : IRecommendationMonitorJobEnqueuer
{
    public void Enqueue(int monitorId, DateTimeOffset scheduledSlot, bool isManual)
    {
        var job = Job.FromExpression<IRecommendationMonitorRunJob>(
            run => run.RunAsync(monitorId, scheduledSlot, isManual, CancellationToken.None));
        backgroundJobClient.Create(job, new EnqueuedState("monitor"));
    }
}

public sealed class RecommendationMonitorDispatcherJob(
    IRecommendationMonitorStore monitorStore,
    IRecommendationMonitorJobEnqueuer jobEnqueuer,
    TimeProvider timeProvider,
    ILogger<RecommendationMonitorDispatcherJob> logger) : IRecommendationMonitorDispatcherJob
{
    public async Task DispatchAsync(CancellationToken cancellationToken, PerformContext? performContext = null)
    {
        var now = timeProvider.GetUtcNow();
        var isManual = performContext?.GetJobParameter<bool>(RecommendationMonitorManualTriggerFilter.JobParameterName) ?? false;
        var slot = isManual ? now : RecommendationMonitorSchedule.GetScheduledSlot(now);
        var monitorIds = await monitorStore.GetActiveMonitorIdsAsync(cancellationToken);
        List<Exception> enqueueErrors = [];
        foreach (var monitorId in monitorIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                jobEnqueuer.Enqueue(monitorId, slot, isManual);
            }
            catch (Exception exception)
            {
                if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
                    throw;
                logger.LogError(exception, "Не удалось поставить в очередь монитор рекомендаций {MonitorId} для слота {Slot}.", monitorId, slot);
                enqueueErrors.Add(exception);
            }
        }
        if (enqueueErrors.Count > 0)
            throw new AggregateException("Не удалось поставить в очередь все мониторы рекомендаций.", enqueueErrors);
    }
}

public interface IRecommendationMonitorRunJob
{
    Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, bool isManual, CancellationToken cancellationToken);
}

public sealed class RecommendationMonitorRunJob(
    IRecommendationMonitorStore monitorStore,
    IRecommendationMonitorCalculationService calculationService,
    TimeProvider timeProvider,
    ILogger<RecommendationMonitorRunJob> logger) : IRecommendationMonitorRunJob
{
    public async Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, bool isManual, CancellationToken cancellationToken)
    {
        var monitor = await monitorStore.GetMonitorAsync(monitorId, cancellationToken);
        if (monitor is null || !monitor.IsActive)
            return;

        try
        {
            var startedAt = timeProvider.GetUtcNow();
            var candidates = await calculationService.GetRecommendationsAsync(
                monitor.Settings,
                monitor.MaximumRating,
                cancellationToken);
            await monitorStore.TrySaveCompletedRunAsync(
                monitorId,
                scheduledSlot,
                startedAt,
                timeProvider.GetUtcNow(),
                candidates,
                monitor.UpdatedAt,
                cancellationToken,
                isManual);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Монитор рекомендаций {MonitorId} завершился ошибкой для слота {Slot}.", monitorId, scheduledSlot);
            throw;
        }
    }
}
