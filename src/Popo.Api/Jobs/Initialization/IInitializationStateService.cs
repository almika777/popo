using Popo.Core.Initialization;

namespace Popo.Api.Jobs.Initialization;

public interface IInitializationStateService
{
    Task EnsureCurrentBootstrapAsync(CancellationToken cancellationToken);

    Task RecoverUnfinishedJobsAsync(CancellationToken cancellationToken);

    Task<InitializationStatus> GetStatusAsync(CancellationToken cancellationToken);

    /// <summary>Проверяет, завершена ли первичная загрузка данных приложения.</summary>
    Task<bool> IsCompleteAsync(CancellationToken cancellationToken);

    Task<string?> GetNextPendingJobKeyAsync(CancellationToken cancellationToken);

    Task<bool> StartJobAsync(string jobKey, CancellationToken cancellationToken);

    Task UpdateProgressAsync(
        string jobKey,
        int processedItems,
        int? totalItems,
        string? phase,
        CancellationToken cancellationToken);

    Task MarkSucceededAsync(string jobKey, CancellationToken cancellationToken);

    Task MarkFailedAsync(string jobKey, string error, CancellationToken cancellationToken);

    Task<bool> RetryFailedJobAutomaticallyAsync(string jobKey, CancellationToken cancellationToken);

    Task<InitializationJobStatus?> RetryJobAsync(string jobKey, CancellationToken cancellationToken);
}
