using Popo.Api.Jobs.Initialization;
using Popo.Core.Common;
using Popo.Core.Initialization;

namespace Popo.Api.Services;

public sealed class InitializationService(IInitializationStateService stateStore)
{
    public Task<InitializationStatus> GetStatusAsync(CancellationToken cancellationToken) =>
        stateStore.GetStatusAsync(cancellationToken);

    public async Task<InitializationStatus> RetryJobAsync(string jobKey, CancellationToken cancellationToken)
    {
        if (!InitializationBootstrap.TryGetJob(jobKey, out var definition))
            throw new ApplicationResourceNotFoundException();

        var status = await stateStore.RetryJobAsync(definition.Key, cancellationToken)
            ?? throw new ApplicationResourceNotFoundException();
        if (status != InitializationJobStatus.Pending)
            throw new ApplicationConflictException($"Задачу нельзя повторить в состоянии {status}.");

        return await stateStore.GetStatusAsync(cancellationToken);
    }
}
