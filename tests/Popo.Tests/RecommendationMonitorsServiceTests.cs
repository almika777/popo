using Popo.Core.Enums;
using Popo.MarketData;
using Popo.Recommendations.Services;
using Popo.Recommendations.Models;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using Popo.Api.Services;
using Popo.Api.Controllers;
using Popo.Api.Models;
using Popo.Core.Common;
using Popo.Recommendations;
using Popo.Recommendations.Monitoring;

namespace Popo.Tests;

[TestFixture]
public sealed class RecommendationMonitorsServiceTests
{
    [Test]
    public async Task CreateMonitor_SavesIndependentSettingsAsAnActiveMonitor()
    {
        var store = new FakeMonitorStore();
        var service = new RecommendationMonitorsService(store, new FakeIssuerStore(), new FakeSecurityStore());
        var request = new RecommendationMonitorRequest(
            "AA+ выше 17%",
            new RecommendationMonitorSettingsRequest(
                CreditRating.AA_plus,
                null,
                30,
                730,
                1_000d,
                90,
                25d,
                17d));

        var result = await service.CreateMonitorAsync(request, CancellationToken.None);

        Assert.That(result.Name, Is.EqualTo(request.Name));
        Assert.That(result.Settings.MinimumYtm, Is.EqualTo(17d));
        Assert.That(result.Settings.MaximumYtm, Is.EqualTo(25d));
        Assert.That(result.MaximumRating, Is.Null);
        Assert.That(result.IsActive, Is.True);
    }

    [Test]
    public async Task UpdateExclusions_SavesIssuerAndSecurityListsToSharedStores()
    {
        var issuerStore = new FakeIssuerStore();
        var securityStore = new FakeSecurityStore();
        var service = new RecommendationMonitorsService(new FakeMonitorStore(), issuerStore, securityStore);

        await service.UpdateExclusionsAsync(
            new RecommendationMonitorExclusionsRequest([5, 9], ["RU000A10F504"]),
            CancellationToken.None);

        Assert.That(issuerStore.Saved, Is.EqualTo(new[] { 5, 9 }));
        Assert.That(securityStore.Saved, Is.EqualTo(new[] { "RU000A10F504" }));
    }

    [Test]
    public void GetMonitor_MissingResourceThrowsNotFoundException()
    {
        var service = new RecommendationMonitorsService(new FakeMonitorStore(), new FakeIssuerStore(), new FakeSecurityStore());

        Assert.ThrowsAsync<ApplicationResourceNotFoundException>(
            async () => await service.GetMonitorAsync(42, CancellationToken.None));
    }

    [Test]
    public void UpdateMonitor_MissingResourceThrowsNotFoundException()
    {
        var store = new FakeMonitorStore();
        var service = new RecommendationMonitorsService(store, new FakeIssuerStore(), new FakeSecurityStore());
        var request = new RecommendationMonitorRequest("Переименовать", new RecommendationMonitorSettingsRequest(
            CreditRating.AA_minus, null, 30, 730, 1_000d, 90));

        Assert.ThrowsAsync<ApplicationResourceNotFoundException>(
            async () => await service.UpdateMonitorAsync(42, request, CancellationToken.None));
    }

    private sealed class FakeMonitorStore : IRecommendationMonitorStore
    {
        public RecommendationMonitor? Saved { get; set; }
        public Task<IReadOnlyList<RecommendationMonitor>> GetMonitorsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<RecommendationMonitor>>([]);
        public Task<RecommendationMonitor?> GetMonitorAsync(int monitorId, CancellationToken cancellationToken) =>
            Task.FromResult(Saved?.Id == monitorId ? Saved : null);
        public Task<IReadOnlyList<int>> GetActiveMonitorIdsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<int>>(Saved is { IsActive: true } ? [Saved.Id] : []);
        public Task<RecommendationMonitor> SaveMonitorAsync(RecommendationMonitor monitor, CancellationToken cancellationToken = default)
        {
            Saved = monitor with { Id = monitor.Id == 0 ? 1 : monitor.Id };
            return Task.FromResult(Saved);
        }
        public Task<bool> DeleteMonitorAsync(int monitorId, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<bool> SetActiveAsync(int monitorId, bool isActive, CancellationToken cancellationToken) => Task.FromResult(false);
        public Task<RecommendationMonitorRun?> TryStartRunAsync(int monitorId, DateTimeOffset scheduledSlot, DateTimeOffset startedAt, CancellationToken cancellationToken = default, bool isManual = false) => throw new NotImplementedException();
        public Task<RecommendationMonitorRun?> TrySaveCompletedRunAsync(int monitorId, DateTimeOffset scheduledSlot, DateTimeOffset startedAt, DateTimeOffset completedAt, IReadOnlyList<BondCandidate> candidates, DateTimeOffset expectedMonitorUpdatedAt, CancellationToken cancellationToken = default, bool isManual = false) => throw new NotImplementedException();
        public Task CompleteRunAsync(long runId, DateTimeOffset completedAt, IReadOnlyList<BondCandidate> candidates, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task FailRunAsync(long runId, DateTimeOffset completedAt, string error, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<IReadOnlyList<RecommendationMonitorRun>> GetRunsAsync(int monitorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<RecommendationMonitorRunDetails?> GetRunDetailsAsync(long runId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class FakeIssuerStore : IExcludedIssuersStore
    {
        public int[] Saved { get; private set; } = [];
        public Task<int[]> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Saved);
        public Task SaveAsync(int[] issuerIds, CancellationToken cancellationToken) { Saved = issuerIds; return Task.CompletedTask; }
    }

    private sealed class FakeSecurityStore : IExcludedSecurityStore
    {
        public string[] Saved { get; private set; } = [];
        public Task<string[]> GetAsync(CancellationToken cancellationToken) => Task.FromResult(Saved);
        public Task SaveAsync(string[] securityIds, CancellationToken cancellationToken) { Saved = securityIds; return Task.CompletedTask; }
    }
}
