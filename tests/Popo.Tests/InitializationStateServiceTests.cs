using NUnit.Framework;
using Popo.Api.Jobs.Initialization;
using Popo.Core.Initialization;
using Popo.Storage.Initialization;

namespace Popo.Tests;

public sealed class InitializationStateServiceTests
{
    [Test]
    public async Task AutomaticRetries_StopAfterThreeAttempts_ManualRetryResetsAttempts()
    {
        var provider = new MemoryProvider();
        var service = new InitializationStateService(provider);
        var ct = CancellationToken.None;
        const string key = "SecUpdateJob";
        await service.EnsureCurrentBootstrapAsync(ct);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            Assert.That(await service.StartJobAsync(key, ct), Is.True);
            Assert.That(await service.StartJobAsync(key, ct), Is.False);
            await service.MarkFailedAsync(key, "Ошибка", ct);
            Assert.That(await service.RetryFailedJobAutomaticallyAsync(key, ct), Is.EqualTo(attempt < 3));
        }

        Assert.That(await service.RetryJobAsync(key, ct), Is.EqualTo(InitializationJobStatus.Pending));
        var state = await provider.GetAsync(InitializationBootstrap.CurrentVersion, key, ct);
        Assert.That(state!.Attempts, Is.Zero);
        Assert.That(state.LastError, Is.Null);
    }

    [Test]
    public async Task Bootstrap_UsesConfiguredOrder_AndIgnoresProgressAfterCompletion()
    {
        var service = new InitializationStateService(new MemoryProvider());
        var ct = CancellationToken.None;
        await service.EnsureCurrentBootstrapAsync(ct);
        var first = InitializationBootstrap.Jobs[0].Key;
        Assert.That(await service.GetNextPendingJobKeyAsync(ct), Is.EqualTo(first));

        await service.StartJobAsync(first, ct);
        await service.UpdateProgressAsync(first, 5, 10, "Загрузка", ct);
        await service.MarkSucceededAsync(first, ct);
        await service.UpdateProgressAsync(first, 1, 10, "Поздний отчёт", ct);

        var job = (await service.GetStatusAsync(ct)).Jobs.Single(x => x.JobKey == first);
        Assert.That(job.Status, Is.EqualTo(InitializationJobStatus.Succeeded));
        Assert.That(job.ProcessedItems, Is.EqualTo(10));
        Assert.That(job.Phase, Is.EqualTo("Завершено"));
        Assert.That(await service.GetNextPendingJobKeyAsync(ct), Is.EqualTo(InitializationBootstrap.Jobs[1].Key));
    }

    [Test]
    public async Task Retry_UsesCanonicalKey_AndLateFailureDoesNotReplaceSuccess()
    {
        var stateService = new InitializationStateService(new MemoryProvider());
        var ct = CancellationToken.None;
        const string key = "SecUpdateJob";
        await stateService.EnsureCurrentBootstrapAsync(ct);
        await stateService.StartJobAsync(key, ct);
        await stateService.MarkFailedAsync(key, "Ошибка", ct);

        var service = new Popo.Api.Services.InitializationService(stateService);
        var status = await service.RetryJobAsync("secupdatejob", ct);
        Assert.That(status.Jobs.Single(x => x.JobKey == key).Status, Is.EqualTo(InitializationJobStatus.Pending));

        await stateService.StartJobAsync(key, ct);
        await stateService.MarkSucceededAsync(key, ct);
        await stateService.MarkFailedAsync(key, "Поздняя ошибка", ct);
        Assert.That((await stateService.GetStatusAsync(ct)).Jobs.Single(x => x.JobKey == key).Status,
            Is.EqualTo(InitializationJobStatus.Succeeded));
    }

    private sealed class MemoryProvider : IInitializationJobStateProvider
    {
        private readonly Dictionary<(string Version, string Key), InitializationJobStateRecord> states = [];

        public Task<IReadOnlyList<InitializationJobStateRecord>> GetAllAsync(string version, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<InitializationJobStateRecord>>(
                states.Values.Where(x => x.BootstrapVersion == version).ToArray());

        public Task<InitializationJobStateRecord?> GetAsync(string version, string jobKey, CancellationToken cancellationToken) =>
            Task.FromResult(states.GetValueOrDefault((version, jobKey)));

        public Task AddMissingAsync(IReadOnlyCollection<InitializationJobStateRecord> values, CancellationToken cancellationToken)
        {
            foreach (var state in values)
                states.TryAdd((state.BootstrapVersion, state.JobKey), state);
            return Task.CompletedTask;
        }

        public Task<bool> TryUpdateAsync(
            InitializationJobStateRecord expected, InitializationJobStateRecord updated, CancellationToken cancellationToken)
        {
            var key = (expected.BootstrapVersion, expected.JobKey);
            if (!states.TryGetValue(key, out var current) ||
                current.Status != expected.Status || current.Attempts != expected.Attempts)
                return Task.FromResult(false);
            states[key] = updated;
            return Task.FromResult(true);
        }

        public Task UpdateProgressAsync(
            string version, string jobKey, int processedItems, int? totalItems, string? phase,
            DateTimeOffset updatedAt, CancellationToken cancellationToken)
        {
            var key = (version, jobKey);
            if (states.TryGetValue(key, out var state) && state.Status == InitializationJobStatus.Running)
                states[key] = state with
                {
                    ProcessedItems = processedItems, TotalItems = totalItems, Phase = phase, UpdatedAt = updatedAt
                };
            return Task.CompletedTask;
        }
    }
}
