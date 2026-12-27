using Popo.Core.Initialization;
using Popo.Storage.Initialization;

namespace Popo.Api.Jobs.Initialization;

public sealed class InitializationStateService(IInitializationJobStateProvider provider) : IInitializationStateService
{
    private const int AutomaticAttemptLimit = 3;
    private const string Version = InitializationBootstrap.CurrentVersion;

    /// <summary>Создаёт записи со статусом ожидания для отсутствующих задач текущей версии.</summary>
    public async Task EnsureCurrentBootstrapAsync(CancellationToken cancellationToken)
    {
        var existing = (await provider.GetAllAsync(Version, cancellationToken)).Select(x => x.JobKey).ToHashSet();
        var missing = InitializationBootstrap.Jobs.Where(x => !existing.Contains(x.Key))
            .Select(x => new InitializationJobStateRecord(Version, x.Key, InitializationJobStatus.Pending,
                0, null, null, 0, null, null, null, DateTimeOffset.UtcNow))
            .ToArray();
        await provider.AddMissingAsync(missing, cancellationToken);
    }

    /// <summary>Возвращает незавершённые и завершившиеся ошибкой задачи текущей версии в статус ожидания.</summary>
    public async Task RecoverUnfinishedJobsAsync(CancellationToken cancellationToken)
    {
        var states = await provider.GetAllAsync(Version, cancellationToken);
        foreach (var state in states.Where(x => x.Status is InitializationJobStatus.Running or InitializationJobStatus.Failed))
            await provider.TryUpdateAsync(state, ResetToPending(state), cancellationToken);
    }

    /// <summary>Возвращает статусы всех настроенных задач, включая ещё не сохранённые.</summary>
    public async Task<InitializationStatus> GetStatusAsync(CancellationToken cancellationToken)
    {
        var states = (await provider.GetAllAsync(Version, cancellationToken)).ToDictionary(x => x.JobKey);
        var jobs = InitializationBootstrap.Jobs.Select(definition => states.TryGetValue(definition.Key, out var state)
            ? ToContract(definition, state)
            : NewPendingState(definition)).ToArray();
        var isComplete = jobs.All(x => x.Status == InitializationJobStatus.Succeeded);
        return new InitializationStatus(Version, !isComplete, isComplete, jobs);
    }

    /// <summary>Проверяет, завершены ли все обязательные задачи первичной загрузки.</summary>
    public async Task<bool> IsCompleteAsync(CancellationToken cancellationToken) =>
        (await GetStatusAsync(cancellationToken)).IsComplete;

    /// <summary>Возвращает первую ожидающую задачу в порядке конфигурации.</summary>
    public async Task<string?> GetNextPendingJobKeyAsync(CancellationToken cancellationToken)
    {
        var pending = (await provider.GetAllAsync(Version, cancellationToken))
            .Where(x => x.Status == InitializationJobStatus.Pending).Select(x => x.JobKey).ToHashSet();
        return InitializationBootstrap.Jobs.Select(x => x.Key).FirstOrDefault(pending.Contains);
    }

    /// <summary>Переводит ожидающую задачу в выполнение и увеличивает число попыток.</summary>
    public async Task<bool> StartJobAsync(string jobKey, CancellationToken cancellationToken)
    {
        var state = await provider.GetAsync(Version, jobKey, cancellationToken);
        if (state is null || state.Status != InitializationJobStatus.Pending) return false;

        var now = DateTimeOffset.UtcNow;
        return await provider.TryUpdateAsync(state, state with
        {
            Status = InitializationJobStatus.Running,
            Attempts = state.Attempts + 1,
            ProcessedItems = 0,
            TotalItems = null,
            Phase = "Подготовка",
            StartedAt = now,
            CompletedAt = null,
            LastError = null,
            UpdatedAt = now
        }, cancellationToken);
    }

    /// <summary>Сохраняет прогресс выполняющейся задачи, ограничивая счётчики снизу нулём.</summary>
    public Task UpdateProgressAsync(
        string jobKey, int processedItems, int? totalItems, string? phase, CancellationToken cancellationToken) =>
        provider.UpdateProgressAsync(Version, jobKey, Math.Max(0, processedItems),
            totalItems is null ? null : Math.Max(0, totalItems.Value), phase, DateTimeOffset.UtcNow, cancellationToken);

    /// <summary>Отмечает задачу завершённой, используя общее количество как итоговое.</summary>
    public async Task MarkSucceededAsync(string jobKey, CancellationToken cancellationToken)
    {
        var state = await provider.GetAsync(Version, jobKey, cancellationToken);
        if (state is null || state.Status != InitializationJobStatus.Running) return;

        var now = DateTimeOffset.UtcNow;
        await provider.TryUpdateAsync(state, state with
        {
            Status = InitializationJobStatus.Succeeded,
            TotalItems = state.TotalItems ?? state.ProcessedItems,
            ProcessedItems = state.TotalItems ?? state.ProcessedItems,
            Phase = "Завершено",
            CompletedAt = now,
            LastError = null,
            UpdatedAt = now
        }, cancellationToken);
    }

    /// <summary>Отмечает ошибку, обрезая сообщение до 4000 символов.</summary>
    public async Task MarkFailedAsync(string jobKey, string error, CancellationToken cancellationToken)
    {
        var state = await provider.GetAsync(Version, jobKey, cancellationToken);
        if (state is null || state.Status != InitializationJobStatus.Running) return;

        await provider.TryUpdateAsync(state, state with
        {
            Status = InitializationJobStatus.Failed,
            Phase = "Ошибка",
            LastError = error.Length > 4000 ? error[..4000] : error,
            UpdatedAt = DateTimeOffset.UtcNow
        }, cancellationToken);
    }

    /// <summary>Возвращает задачу в ожидание, пока число попыток меньше установленного лимита.</summary>
    public async Task<bool> RetryFailedJobAutomaticallyAsync(string jobKey, CancellationToken cancellationToken)
    {
        var state = await provider.GetAsync(Version, jobKey, cancellationToken);
        if (state is null || state.Status != InitializationJobStatus.Failed || state.Attempts >= AutomaticAttemptLimit)
            return false;

        return await provider.TryUpdateAsync(state, state with
        {
            Status = InitializationJobStatus.Pending,
            ProcessedItems = 0,
            TotalItems = null,
            Phase = "Автоматический повтор",
            LastError = null,
            UpdatedAt = DateTimeOffset.UtcNow
        }, cancellationToken);
    }

    /// <summary>Сбрасывает ошибочную задачу к ожиданию и возвращает её статус или null.</summary>
    public async Task<InitializationJobStatus?> RetryJobAsync(string jobKey, CancellationToken cancellationToken)
    {
        var state = await provider.GetAsync(Version, jobKey, cancellationToken);
        if (state is null) return null;
        if (state.Status != InitializationJobStatus.Failed) return state.Status;

        if (await provider.TryUpdateAsync(state, ResetToPending(state), cancellationToken))
            return InitializationJobStatus.Pending;

        return (await provider.GetAsync(Version, jobKey, cancellationToken))?.Status;
    }

    /// <summary>Преобразует сохранённое состояние в контракт с именем из конфигурации.</summary>
    private static InitializationJobState ToContract(
        InitializationJobDefinition definition, InitializationJobStateRecord state) =>
        new(definition.Key, definition.DisplayName, state.Status, state.ProcessedItems, state.TotalItems,
            state.Phase, state.Attempts, state.StartedAt, state.CompletedAt, state.LastError, state.UpdatedAt);

    /// <summary>Создаёт контракт ожидающей задачи, которой ещё нет в базе данных.</summary>
    private static InitializationJobState NewPendingState(InitializationJobDefinition definition) =>
        new(definition.Key, definition.DisplayName, InitializationJobStatus.Pending, 0, null,
            "Ожидание запуска", 0, null, null, null, DateTimeOffset.UtcNow);

    /// <summary>Сбрасывает статус, счётчики, временные метки и ошибку задачи.</summary>
    private static InitializationJobStateRecord ResetToPending(InitializationJobStateRecord state) =>
        state with
        {
            Status = InitializationJobStatus.Pending,
            ProcessedItems = 0,
            TotalItems = null,
            Phase = "Ожидание запуска",
            Attempts = 0,
            StartedAt = null,
            CompletedAt = null,
            LastError = null,
            UpdatedAt = DateTimeOffset.UtcNow
        };
}
