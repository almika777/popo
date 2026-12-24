using Popo.Core.Enums;
using Popo.MarketData;
using Popo.Storage;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Popo.Recommendations;
using Popo.Recommendations.Monitoring;
using Popo.Storage.Entities;

namespace Popo.Recommendations.Persistence;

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
            .Where(x => x.IsActive)
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .ToArrayAsync(cancellationToken);
    }

    public async Task<RecommendationMonitor> SaveMonitorAsync(
        RecommendationMonitor monitor,
        CancellationToken cancellationToken = default)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        RecommendationMonitorEntity entity;
        if (monitor.Id == 0)
        {
            entity = new RecommendationMonitorEntity { CreatedAt = DateTimeOffset.UtcNow };
            db.RecommendationMonitors.Add(entity);
        }
        else
        {
            entity = await LockMonitorAsync(db, monitor.Id, cancellationToken)
                ?? throw new KeyNotFoundException($"Монитор {monitor.Id} не найден.");
        }

        entity.Name = monitor.Name.Trim();
        entity.SettingsJson = JsonSerializer.Serialize(monitor.Settings, JsonOptions);
        entity.MaximumRating = monitor.MaximumRating is null ? null : (int)monitor.MaximumRating.Value;
        entity.IsActive = monitor.IsActive;
        entity.UpdatedAt = NextUpdatedAt(entity.UpdatedAt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDomain(entity);
    }

    public async Task<bool> DeleteMonitorAsync(int monitorId, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var entity = await LockMonitorAsync(db, monitorId, cancellationToken);
        if (entity is null)
            return false;

        await db.RecommendationMonitorRuns
            .Where(x => x.MonitorId == monitorId)
            .ExecuteDeleteAsync(cancellationToken);
        db.RecommendationMonitors.Remove(entity);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<bool> SetActiveAsync(int monitorId, bool isActive, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var entity = await LockMonitorAsync(db, monitorId, cancellationToken);
        if (entity is null)
            return false;

        entity.IsActive = isActive;
        entity.UpdatedAt = NextUpdatedAt(entity.UpdatedAt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    public async Task<RecommendationMonitorRun?> TryStartRunAsync(
        int monitorId,
        DateTimeOffset scheduledSlot,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken = default,
        bool isManual = false)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var normalizedSlot = scheduledSlot.ToUniversalTime();
        if (!isManual && await db.RecommendationMonitorRuns.AsNoTracking().AnyAsync(
                x => x.MonitorId == monitorId && x.ScheduledSlot == normalizedSlot && !x.IsManual,
                cancellationToken))
            return null;

        var entity = new RecommendationMonitorRunEntity
        {
            MonitorId = monitorId,
            ScheduledSlot = normalizedSlot,
            StartedAt = startedAt.ToUniversalTime(),
            IsManual = isManual,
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
            if (!isManual && await db.RecommendationMonitorRuns.AsNoTracking().AnyAsync(
                    x => x.MonitorId == monitorId && x.ScheduledSlot == normalizedSlot && !x.IsManual,
                    cancellationToken))
                return null;
            throw;
        }

        return ToDomain(entity);
    }

    public async Task<RecommendationMonitorRun?> TrySaveCompletedRunAsync(
        int monitorId,
        DateTimeOffset scheduledSlot,
        DateTimeOffset startedAt,
        DateTimeOffset completedAt,
        IReadOnlyList<BondCandidate> candidates,
        DateTimeOffset expectedMonitorUpdatedAt,
        CancellationToken cancellationToken = default,
        bool isManual = false)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var monitor = await LockMonitorAsync(db, monitorId, cancellationToken);
        if (monitor is null || !monitor.IsActive || monitor.UpdatedAt != expectedMonitorUpdatedAt.ToUniversalTime())
            return null;

        var latest = await db.RecommendationMonitorRuns.AsTracking()
            .Where(x => x.MonitorId == monitorId && x.Status == (int)RecommendationMonitorRunStatus.Completed && x.CandidateCount > 0)
            .OrderByDescending(x => x.ScheduledSlot)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var normalizedSlot = scheduledSlot.ToUniversalTime();
        var lastCheckedSlot = monitor.LastCheckedSlot ?? latest?.ScheduledSlot;
        if (lastCheckedSlot is not null &&
            (normalizedSlot < lastCheckedSlot || (!isManual && normalizedSlot == lastCheckedSlot)))
            return null;

        monitor.LastCheckedSlot = normalizedSlot;
        var wasEmpty = monitor.LastCheckWasEmpty;
        monitor.LastCheckWasEmpty = candidates.Count == 0;
        if (candidates.Count == 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }

        RecommendationMonitorRunEntity entity;
        if (latest is not null && !wasEmpty && SameSecurities(latest.CandidatesJson, candidates))
        {
            entity = latest;
        }
        else
        {
            entity = new RecommendationMonitorRunEntity { MonitorId = monitorId };
            db.RecommendationMonitorRuns.Add(entity);
        }

        entity.ScheduledSlot = normalizedSlot;
        entity.StartedAt = startedAt.ToUniversalTime();
        entity.CompletedAt = completedAt.ToUniversalTime();
        entity.IsManual = isManual;
        entity.Status = (int)RecommendationMonitorRunStatus.Completed;
        entity.Error = null;
        entity.CandidatesJson = JsonSerializer.Serialize(candidates, JsonOptions);
        entity.CandidateCount = candidates.Count;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToDomain(entity);
    }

    private static bool SameSecurities(string previousJson, IReadOnlyList<BondCandidate> candidates)
    {
        var previous = JsonSerializer.Deserialize<List<BondCandidate>>(previousJson, JsonOptions) ?? [];
        if (previous.Count != candidates.Count)
            return false;

        var previousKeys = previous.Select(x => (x.SecId.ToUpperInvariant(), x.BoardId.ToUpperInvariant())).ToHashSet();
        return previousKeys.SetEquals(candidates.Select(x => (x.SecId.ToUpperInvariant(), x.BoardId.ToUpperInvariant())));
    }

    private static DateTimeOffset NextUpdatedAt(DateTimeOffset previous)
    {
        var now = DateTimeOffset.UtcNow;
        var ticks = now.Ticks - now.Ticks % 10;
        var previousTicks = previous.ToUniversalTime().Ticks;
        return new DateTimeOffset(ticks <= previousTicks ? previousTicks + 10 : ticks, TimeSpan.Zero);
    }

    private static async Task<RecommendationMonitorEntity?> LockMonitorAsync(
        PopoDbContext db, int monitorId, CancellationToken cancellationToken)
    {
        var monitors = await db.RecommendationMonitors
            .FromSqlInterpolated($"SELECT * FROM \"RecommendationMonitors\" WHERE \"Id\" = {monitorId} FOR UPDATE")
            .AsTracking()
            .ToListAsync(cancellationToken);
        return monitors.SingleOrDefault();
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
            .ThenByDescending(x => x.Id)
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
        entity.UpdatedAt);

    private static RecommendationMonitorRun ToDomain(RecommendationMonitorRunEntity entity) => new(
        entity.Id,
        entity.MonitorId,
        entity.ScheduledSlot,
        entity.StartedAt,
        entity.CompletedAt,
        (RecommendationMonitorRunStatus)entity.Status,
        entity.Error,
        entity.CandidateCount,
        entity.IsManual);
}
