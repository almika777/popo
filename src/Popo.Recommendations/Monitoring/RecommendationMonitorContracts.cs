using Popo.Core.Enums;
using Popo.MarketData;
namespace Popo.Recommendations.Monitoring;

public sealed record RecommendationMonitor(
    int Id,
    string Name,
    InvestmentStrategySettings Settings,
    CreditRating? MaximumRating,
    bool IsActive,
    DateTimeOffset UpdatedAt = default);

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
    int CandidateCount,
    bool IsManual = false);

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
        CancellationToken cancellationToken = default,
        bool isManual = false);
    Task<RecommendationMonitorRun?> TrySaveCompletedRunAsync(
        int monitorId,
        DateTimeOffset scheduledSlot,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt,
        IReadOnlyList<BondCandidate> candidates,
        DateTimeOffset expectedMonitorUpdatedAt,
        CancellationToken cancellationToken = default,
        bool isManual = false);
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
