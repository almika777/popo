namespace Popo.Api.Jobs;

// Hangfire хранит имя типа и сигнатуру метода в БД для заданий, поставленных до обновления.
public sealed class LegacyRecommendationMonitorDispatcherJob(IRecommendationMonitorDispatcherJob dispatcher)
{
    public Task DispatchAsync(CancellationToken cancellationToken) => dispatcher.DispatchAsync(cancellationToken);
}

public sealed class LegacyRecommendationMonitorRunJob(IRecommendationMonitorRunJob job)
{
    public Task RunAsync(int monitorId, DateTimeOffset scheduledSlot, CancellationToken cancellationToken) =>
        job.RunAsync(monitorId, scheduledSlot, false, cancellationToken);
}
