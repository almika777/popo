namespace Popo.Core.Recommendations.Monitoring;

public sealed record RecommendationMonitor(
    int Id,
    string Name,
    InvestmentStrategySettings Settings,
    CreditRating? MaximumRating,
    bool IsActive,
    bool IsDeleted = false);

public enum RecommendationMonitorRunStatus
{
    Running,
    Completed,
    Failed
}

public sealed record RecommendationMonitorRun(
    long Id,
    int MonitorId,
    DateTimeOffset ScheduledSlot,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    RecommendationMonitorRunStatus Status,
    string? Error,
    int CandidateCount);

public sealed record RecommendationMonitorRunDetails(
    RecommendationMonitorRun Run,
    IReadOnlyList<BondCandidate> Candidates);

public interface IRecommendationMonitorStore
{
    Task<IReadOnlyList<RecommendationMonitor>> GetMonitorsAsync(CancellationToken cancellationToken);
    Task<RecommendationMonitor?> GetMonitorAsync(int monitorId, CancellationToken cancellationToken);
    Task<IReadOnlyList<int>> GetActiveMonitorIdsAsync(CancellationToken cancellationToken);
    Task<RecommendationMonitor> SaveMonitorAsync(RecommendationMonitor monitor, CancellationToken cancellationToken = default);
    Task<bool> DeleteMonitorAsync(int monitorId, CancellationToken cancellationToken);
    Task<bool> SetActiveAsync(int monitorId, bool isActive, CancellationToken cancellationToken);
    Task<RecommendationMonitorRun?> TryStartRunAsync(
        int monitorId,
        DateTimeOffset scheduledSlot,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken = default);
    Task CompleteRunAsync(
        long runId,
        DateTimeOffset completedAt,
        IReadOnlyList<BondCandidate> candidates,
        CancellationToken cancellationToken = default);
    Task FailRunAsync(
        long runId,
        DateTimeOffset completedAt,
        string error,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecommendationMonitorRun>> GetRunsAsync(int monitorId, CancellationToken cancellationToken);
    Task<RecommendationMonitorRunDetails?> GetRunDetailsAsync(long runId, CancellationToken cancellationToken = default);
}

public interface IRecommendationMonitorCalculationService
{
    Task<IReadOnlyList<BondCandidate>> GetRecommendationsAsync(
        InvestmentStrategySettings settings,
        CreditRating? maximumRating,
        CancellationToken cancellationToken);
}
