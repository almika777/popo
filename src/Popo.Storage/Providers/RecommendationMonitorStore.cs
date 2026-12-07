using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Popo.Core.Recommendations;
using Popo.Core.Recommendations.Monitoring;
using Popo.Storage.Entities;

namespace Popo.Storage.Providers;

public sealed class RecommendationMonitorStore(IDbContextFactory<PopoDbContext> contextFactory) : IRecommendationMonitorStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<RecommendationMonitor>> GetMonitorsAsync(CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await db.RecommendationMonitors.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(cancellationToken);
        return entities.Select(ToDomain).ToArray();
    }

    public async Task<RecommendationMonitor?> GetMonitorAsync(int monitorId, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.RecommendationMonitors.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == monitorId, cancellationToken);
        return entity is null ? null : ToDomain(entity);
    }

    public async Task<IReadOnlyList<int>> GetActiveMonitorIdsAsync(CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.RecommendationMonitors.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<RecommendationMonitor> SaveMonitorAsync(
        RecommendationMonitor monitor,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        RecommendationMonitorEntity entity;
        if (monitor.Id == 0)
        {
            entity = new RecommendationMonitorEntity { CreatedAt = DateTimeOffset.UtcNow };
            db.RecommendationMonitors.Add(entity);
        }
        else
        {
            entity = await db.RecommendationMonitors.AsTracking()
                .SingleOrDefaultAsync(x => x.Id == monitor.Id, cancellationToken)
                ?? throw new KeyNotFoundException($"Монитор {monitor.Id} не найден.");
        }

        entity.Name = monitor.Name.Trim();
        entity.SettingsJson = JsonSerializer.Serialize(monitor.Settings, JsonOptions);
        entity.MaximumRating = monitor.MaximumRating is null ? null : (int)monitor.MaximumRating.Value;
        entity.IsActive = monitor.IsActive;
        entity.IsDeleted = monitor.IsDeleted;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return ToDomain(entity);
    }

    public async Task<bool> DeleteMonitorAsync(int monitorId, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.RecommendationMonitors.AsTracking()
            .SingleOrDefaultAsync(x => x.Id == monitorId, cancellationToken);
        if (entity is null || entity.IsDeleted)
            return false;

        entity.IsActive = false;
        entity.IsDeleted = true;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetActiveAsync(int monitorId, bool isActive, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.RecommendationMonitors.AsTracking()
            .SingleOrDefaultAsync(x => x.Id == monitorId && !x.IsDeleted, cancellationToken);
        if (entity is null)
            return false;

        entity.IsActive = isActive;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<RecommendationMonitorRun?> TryStartRunAsync(
        int monitorId,
        DateTimeOffset scheduledSlot,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var normalizedSlot = scheduledSlot.ToUniversalTime();
        if (await db.RecommendationMonitorRuns.AsNoTracking().AnyAsync(
                x => x.MonitorId == monitorId && x.ScheduledSlot == normalizedSlot,
                cancellationToken))
            return null;

        var entity = new RecommendationMonitorRunEntity
        {
            MonitorId = monitorId,
            ScheduledSlot = normalizedSlot,
            StartedAt = startedAt.ToUniversalTime(),
            Status = (int)RecommendationMonitorRunStatus.Running,
            CandidatesJson = "[]"
        };
        db.RecommendationMonitorRuns.Add(entity);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            if (await db.RecommendationMonitorRuns.AsNoTracking().AnyAsync(
                    x => x.MonitorId == monitorId && x.ScheduledSlot == normalizedSlot,
                    cancellationToken))
                return null;
            throw;
        }

        return ToDomain(entity);
    }

    public async Task CompleteRunAsync(
        long runId,
        DateTimeOffset completedAt,
        IReadOnlyList<BondCandidate> candidates,
        CancellationToken cancellationToken = default)
    {
        var entity = await GetRunForUpdateAsync(runId, cancellationToken);
        entity.Status = (int)RecommendationMonitorRunStatus.Completed;
        entity.CompletedAt = completedAt.ToUniversalTime();
        entity.Error = null;
        entity.CandidatesJson = JsonSerializer.Serialize(candidates, JsonOptions);
        entity.CandidateCount = candidates.Count;
        await SaveRunAsync(entity, cancellationToken);
    }

    public async Task FailRunAsync(
        long runId,
        DateTimeOffset completedAt,
        string error,
        CancellationToken cancellationToken = default)
    {
        var entity = await GetRunForUpdateAsync(runId, cancellationToken);
        entity.Status = (int)RecommendationMonitorRunStatus.Failed;
        entity.CompletedAt = completedAt.ToUniversalTime();
        entity.Error = error;
        entity.CandidatesJson = "[]";
        entity.CandidateCount = 0;
        await SaveRunAsync(entity, cancellationToken);
    }

    public async Task<IReadOnlyList<RecommendationMonitorRun>> GetRunsAsync(
        int monitorId,
        CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entities = await db.RecommendationMonitorRuns.AsNoTracking()
            .Where(x => x.MonitorId == monitorId)
            .OrderByDescending(x => x.ScheduledSlot)
            .ToArrayAsync(cancellationToken);
        return entities.Select(ToDomain).ToArray();
    }

    public async Task<RecommendationMonitorRunDetails?> GetRunDetailsAsync(
        long runId,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.RecommendationMonitorRuns.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == runId, cancellationToken);
        if (entity is null)
            return null;

        var candidates = JsonSerializer.Deserialize<List<BondCandidate>>(entity.CandidatesJson, JsonOptions) ?? [];
        return new RecommendationMonitorRunDetails(ToDomain(entity), candidates);
    }

    private async Task<RecommendationMonitorRunEntity> GetRunForUpdateAsync(long runId, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await db.RecommendationMonitorRuns.AsTracking()
            .SingleOrDefaultAsync(x => x.Id == runId, cancellationToken)
            ?? throw new KeyNotFoundException($"Запуск {runId} не найден.");
    }

    private async Task SaveRunAsync(RecommendationMonitorRunEntity entity, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        db.RecommendationMonitorRuns.Update(entity);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static RecommendationMonitor ToDomain(RecommendationMonitorEntity entity) => new(
        entity.Id,
        entity.Name,
        JsonSerializer.Deserialize<InvestmentStrategySettings>(entity.SettingsJson, JsonOptions)
            ?? InvestmentStrategySettings.Defaults,
        entity.MaximumRating is null ? null : (CreditRating)entity.MaximumRating.Value,
        entity.IsActive,
        entity.IsDeleted);

    private static RecommendationMonitorRun ToDomain(RecommendationMonitorRunEntity entity) => new(
        entity.Id,
        entity.MonitorId,
        entity.ScheduledSlot,
        entity.StartedAt,
        entity.CompletedAt,
        (RecommendationMonitorRunStatus)entity.Status,
        entity.Error,
        entity.CandidateCount);
}
