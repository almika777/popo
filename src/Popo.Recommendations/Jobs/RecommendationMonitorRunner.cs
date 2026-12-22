using Microsoft.Extensions.Logging;
using Popo.Recommendations.Monitoring;

namespace Popo.Recommendations.Jobs;

public sealed class RecommendationMonitorRunner(
    IRecommendationMonitorStore monitorStore,
    IRecommendationMonitorCalculationService calculationService,
    TimeProvider timeProvider,
    ILogger<RecommendationMonitorRunner> logger)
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
