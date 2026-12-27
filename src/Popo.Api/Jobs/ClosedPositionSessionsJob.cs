using Popo.Api.Jobs.Initialization;
using Hangfire;
using Popo.Core.Initialization;
using Popo.Portfolio.ClosedSessions;

namespace Popo.Api.Jobs.Jobs;

public sealed class ClosedPositionSessionsJob(
    AllPortfoliosClosedSessionsService service,
    IInitializationStateService initializationStateStore,
    JobStorage jobStorage,
    ILogger<ClosedPositionSessionsJob> logger) : IClosedPositionSessionsJob
{
    /// <summary>Проверяет готовность данных, блокирует параллельный запуск и пересчитывает закрытые сессии.</summary>
    public async Task UpdateAsync(CancellationToken cancellationToken = default)
    {
        if (!await initializationStateStore.IsCompleteAsync(cancellationToken))
            throw new InvalidOperationException("Пересчёт закрытых сессий доступен после первичной загрузки данных.");

        using var connection = jobStorage.GetConnection();
        using var calculationLock = connection.AcquireDistributedLock(
            "closed-position-sessions-recalculation", TimeSpan.FromMinutes(15));
        logger.LogInformation("Начат пересчёт закрытых сессий позиций.");
        try
        {
            var count = await service.RecalculateAsync(cancellationToken);
            logger.LogInformation("Пересчёт закрытых сессий завершён: {SessionCount} сессий.", count);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Пересчёт закрытых сессий завершился ошибкой; для портфелей с ошибками прежний снимок сохранён.");
            throw;
        }
    }
}
