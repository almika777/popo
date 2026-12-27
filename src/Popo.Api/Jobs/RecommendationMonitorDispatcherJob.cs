using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;
using Popo.Api.Jobs.Jobs;
using Popo.Recommendations.Jobs;

namespace Popo.Api.Jobs;

public interface IRecommendationMonitorDispatcherJob
{
    Task DispatchAsync(CancellationToken cancellationToken);
    Task DispatchAsync(CancellationToken cancellationToken, PerformContext? performContext);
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
    RecommendationMonitorDispatcher dispatcher,
    TimeProvider timeProvider) : IRecommendationMonitorDispatcherJob
{
    public Task DispatchAsync(CancellationToken cancellationToken) => DispatchAsync(cancellationToken, null);

    public Task DispatchAsync(CancellationToken cancellationToken, PerformContext? performContext)
    {
        var now = timeProvider.GetUtcNow();
        var isManual = performContext?.GetJobParameter<bool>(RecommendationMonitorManualTriggerFilter.JobParameterName) ?? false;
        var slot = isManual ? now : RecommendationMonitorSchedule.GetScheduledSlot(now);
        return dispatcher.DispatchAsync(slot, isManual, cancellationToken);
    }
}

public interface IRecommendationMonitorRunJob
{
    Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, bool isManual, CancellationToken cancellationToken);
}

public sealed class RecommendationMonitorRunJob(RecommendationMonitorRunner runner) : IRecommendationMonitorRunJob
{
    public Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, bool isManual, CancellationToken cancellationToken) =>
        runner.RunAsync(monitorId, scheduledSlot, isManual, cancellationToken);
}
