using Microsoft.Extensions.Logging;
using Popo.Recommendations.Monitoring;

namespace Popo.Recommendations.Jobs;

public sealed class RecommendationMonitorDispatcher(
    IRecommendationMonitorStore monitorStore,
    IRecommendationMonitorJobEnqueuer jobEnqueuer,
    ILogger<RecommendationMonitorDispatcher> logger)
{
    public async Task DispatchAsync(DateTimeOffset slot, bool isManual, CancellationToken cancellationToken)
    {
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

