namespace Popo.Storage.Entities;

public sealed class RecommendationMonitorRunEntity
{
    public long Id { get; set; }
    public int MonitorId { get; set; }
    public DateTimeOffset ScheduledSlot { get; set; }
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public int Status { get; set; }
    public string? Error { get; set; }
    public string CandidatesJson { get; set; } = "[]";
    public int CandidateCount { get; set; }
    public bool IsManual { get; set; }
    public RecommendationMonitorEntity Monitor { get; set; } = null!;
}
