using Microsoft.EntityFrameworkCore;
using Npgsql;
using Popo.Core.Initialization;
using Popo.Storage.Entities;

namespace Popo.Storage.Initialization;

public sealed record InitializationJobStateRecord(
    string BootstrapVersion,
    string JobKey,
    InitializationJobStatus Status,
    int ProcessedItems,
    int? TotalItems,
    string? Phase,
    int Attempts,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    string? LastError,
    DateTimeOffset UpdatedAt);

public interface IInitializationJobStateProvider
{
    Task<IReadOnlyList<InitializationJobStateRecord>> GetAllAsync(string version, CancellationToken cancellationToken);
    Task<InitializationJobStateRecord?> GetAsync(string version, string jobKey, CancellationToken cancellationToken);
    Task AddMissingAsync(IReadOnlyCollection<InitializationJobStateRecord> states, CancellationToken cancellationToken);
    Task<bool> TryUpdateAsync(
        InitializationJobStateRecord expected, InitializationJobStateRecord updated, CancellationToken cancellationToken);
    Task UpdateProgressAsync(
        string version, string jobKey, int processedItems, int? totalItems, string? phase,
        DateTimeOffset updatedAt, CancellationToken cancellationToken);
}

public sealed class InitializationJobStateProvider(IDbContextFactory<PopoDbContext> factory)
    : IInitializationJobStateProvider
{
    public async Task<IReadOnlyList<InitializationJobStateRecord>> GetAllAsync(
        string version, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var states = await db.InitializationJobStates.AsNoTracking()
            .Where(x => x.BootstrapVersion == version).ToListAsync(cancellationToken);
        return states.Select(ToRecord).ToArray();
    }

    /// <summary>Ищет запись задачи по ключу и версии загрузки.</summary>
    public async Task<InitializationJobStateRecord?> GetAsync(
        string version, string jobKey, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var state = await db.InitializationJobStates.AsNoTracking()
            .SingleOrDefaultAsync(x => x.BootstrapVersion == version && x.JobKey == jobKey, cancellationToken);
        return state is null ? null : ToRecord(state);
    }

    public async Task AddMissingAsync(
        IReadOnlyCollection<InitializationJobStateRecord> states, CancellationToken cancellationToken)
    {
        var pending = states.ToArray();
        while (pending.Length > 0)
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            db.InitializationJobStates.AddRange(pending.Select(x => new InitializationJobStateEntity
            {
                BootstrapVersion = x.BootstrapVersion,
                JobKey = x.JobKey,
                Status = x.Status,
                ProcessedItems = x.ProcessedItems,
                TotalItems = x.TotalItems,
                Phase = x.Phase,
                Attempts = x.Attempts,
                StartedAt = x.StartedAt,
                CompletedAt = x.CompletedAt,
                LastError = x.LastError,
                UpdatedAt = x.UpdatedAt
            }));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_InitializationJobStates" })
            {
                // Другая копия приложения могла создать те же записи.
                var versions = pending.Select(x => x.BootstrapVersion).Distinct().ToArray();
                var existing = (await db.InitializationJobStates.AsNoTracking()
                    .Where(x => versions.Contains(x.BootstrapVersion))
                    .Select(x => new { x.BootstrapVersion, x.JobKey }).ToListAsync(cancellationToken))
                    .Select(x => (x.BootstrapVersion, x.JobKey)).ToHashSet();
                var missing = pending.Where(x => !existing.Contains((x.BootstrapVersion, x.JobKey))).ToArray();
                if (missing.Length == pending.Length) throw;
                pending = missing;
            }
        }
    }

    public async Task<bool> TryUpdateAsync(
        InitializationJobStateRecord expected, InitializationJobStateRecord updated, CancellationToken cancellationToken)
    {
        if (expected.BootstrapVersion != updated.BootstrapVersion || expected.JobKey != updated.JobKey)
            throw new ArgumentException("Ключ состояния нельзя изменять.", nameof(updated));

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        var count = await db.InitializationJobStates
            .Where(x => x.BootstrapVersion == expected.BootstrapVersion && x.JobKey == expected.JobKey
                && x.Status == expected.Status && x.Attempts == expected.Attempts)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, updated.Status)
                .SetProperty(x => x.ProcessedItems, updated.ProcessedItems)
                .SetProperty(x => x.TotalItems, updated.TotalItems)
                .SetProperty(x => x.Phase, updated.Phase)
                .SetProperty(x => x.Attempts, updated.Attempts)
                .SetProperty(x => x.StartedAt, updated.StartedAt)
                .SetProperty(x => x.CompletedAt, updated.CompletedAt)
                .SetProperty(x => x.LastError, updated.LastError)
                .SetProperty(x => x.UpdatedAt, updated.UpdatedAt), cancellationToken);
        return count == 1;
    }

    public async Task UpdateProgressAsync(
        string version, string jobKey, int processedItems, int? totalItems, string? phase,
        DateTimeOffset updatedAt, CancellationToken cancellationToken)
    {
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.InitializationJobStates
            .Where(x => x.BootstrapVersion == version && x.JobKey == jobKey
                && x.Status == InitializationJobStatus.Running)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.ProcessedItems, processedItems)
                .SetProperty(x => x.TotalItems, totalItems)
                .SetProperty(x => x.Phase, phase)
                .SetProperty(x => x.UpdatedAt, updatedAt), cancellationToken);
    }

    private static InitializationJobStateRecord ToRecord(InitializationJobStateEntity state) =>
        new(state.BootstrapVersion, state.JobKey, state.Status, state.ProcessedItems, state.TotalItems,
            state.Phase, state.Attempts, state.StartedAt, state.CompletedAt, state.LastError, state.UpdatedAt);
}
