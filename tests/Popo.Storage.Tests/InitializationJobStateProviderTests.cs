using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.Core.Initialization;
using Popo.Storage.Initialization;

namespace Popo.Storage.Tests;

public sealed class InitializationJobStateProviderTests
{
    [Test]
    public async Task ConcurrentCreationAndClaim_PreserveOneStateAndOneWinner()
    {
        var version = Guid.NewGuid().ToString("N");
        const string key = "TestJob";
        var ct = CancellationToken.None;
        var provider = new InitializationJobStateProvider(TestDatabase.ContextFactory);
        var pending = new InitializationJobStateRecord(
            version, key, InitializationJobStatus.Pending, 0, null, null, 0, null, null, null, DateTimeOffset.UtcNow);

        try
        {
            await Task.WhenAll(provider.AddMissingAsync([pending], ct), provider.AddMissingAsync([pending], ct));
            var stored = (await provider.GetAsync(version, key, ct))!;
            var running = stored with { Status = InitializationJobStatus.Running, Attempts = 1 };
            var claims = await Task.WhenAll(
                provider.TryUpdateAsync(stored, running, ct),
                provider.TryUpdateAsync(stored, running, ct));
            Assert.That(claims.Count(x => x), Is.EqualTo(1));

            var current = (await provider.GetAsync(version, key, ct))!;
            Assert.That(await provider.TryUpdateAsync(current,
                current with { Status = InitializationJobStatus.Succeeded, ProcessedItems = 10 }, ct), Is.True);
            await provider.UpdateProgressAsync(version, key, 1, 10, "Поздний отчёт", DateTimeOffset.UtcNow, ct);
            var completed = (await provider.GetAsync(version, key, ct))!;
            Assert.That(completed.Status, Is.EqualTo(InitializationJobStatus.Succeeded));
            Assert.That(completed.ProcessedItems, Is.EqualTo(10));
        }
        finally
        {
            await using var db = await TestDatabase.ContextFactory.CreateDbContextAsync(ct);
            await db.InitializationJobStates.Where(x => x.BootstrapVersion == version).ExecuteDeleteAsync(ct);
        }
    }
}
