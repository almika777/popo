namespace Popo.Recommendations.Jobs;

public interface IRecommendationMonitorJobEnqueuer
{
    void Enqueue(int monitorId, DateTimeOffset scheduledSlot, bool isManual);
}

