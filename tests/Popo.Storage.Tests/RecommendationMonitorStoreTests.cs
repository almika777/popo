using Popo.Core.Enums;
using Popo.Recommendations.Persistence;
using NUnit.Framework;
using Popo.Recommendations;
using Popo.Recommendations.Monitoring;
using Popo.Storage.Providers;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class RecommendationMonitorStoreTests
{
    [Test]
    public async Task CompletedRuns_UpdateUnchangedCompositionAndCreateSnapshotsForChangesAndEmptyGap()
    {
        await using var database = new SharedMonitorTestData();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var created = await store.SaveMonitorAsync(new(0, "Snapshot test", Settings(CreditRating.AA, 17d, 25d), null, true));
        database.Add(created.Id);
        var monitor = (await store.GetMonitorAsync(created.Id, CancellationToken.None))!;
        var slot = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        var a = Candidate("A", 18);
        var b = Candidate("B", 19);

        async Task<RecommendationMonitorRun?> Save(int minutes, params BondCandidate[] bonds) =>
            await store.TrySaveCompletedRunAsync(monitor.Id, slot.AddMinutes(minutes), slot.AddMinutes(minutes),
                slot.AddMinutes(minutes).AddSeconds(1), bonds, monitor.UpdatedAt);

        var first = await Save(0, a, b);
        var updated = await Save(5, b with { Ytm = 20 }, a);
        var updatedDetails = await store.GetRunDetailsAsync(first!.Id);
        Assert.Multiple(() =>
        {
            Assert.That(updated!.Id, Is.EqualTo(first.Id));
            Assert.That(updatedDetails!.Run.ScheduledSlot, Is.EqualTo(slot.AddMinutes(5)));
            Assert.That(updatedDetails.Candidates.Single(x => x.SecId == "B").Ytm, Is.EqualTo(20));
        });

        var changed = await Save(10, a);
        var empty = await Save(15);
        var returned = await Save(20, a);
        var history = await store.GetRunsAsync(monitor.Id, CancellationToken.None);
        Assert.Multiple(() =>
        {
            Assert.That(changed!.Id, Is.Not.EqualTo(first.Id));
            Assert.That(empty, Is.Null);
            Assert.That(returned!.Id, Is.Not.EqualTo(changed.Id));
            Assert.That(history, Has.Count.EqualTo(3));
        });
    }

    [Test]
    public async Task CompletedRun_DoesNotPublishResultCalculatedBeforeMonitorSettingsChanged()
    {
        await using var database = new SharedMonitorTestData();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var created = await store.SaveMonitorAsync(new(0, "Stale settings", Settings(CreditRating.AA, 17d, 25d), null, true));
        database.Add(created.Id);
        var original = (await store.GetMonitorAsync(created.Id, CancellationToken.None))!;
        await store.SaveMonitorAsync(original with { Settings = Settings(CreditRating.AAA, 20d, 25d) });
        var updated = (await store.GetMonitorAsync(created.Id, CancellationToken.None))!;
        var slot = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

        var stale = await store.TrySaveCompletedRunAsync(created.Id, slot, slot, slot.AddSeconds(1),
            [Candidate("A", 18)], original.UpdatedAt);
        var current = await store.TrySaveCompletedRunAsync(created.Id, slot, slot, slot.AddSeconds(2),
            [Candidate("B", 21)], updated.UpdatedAt);
        var history = await store.GetRunsAsync(created.Id, CancellationToken.None);
        var details = await store.GetRunDetailsAsync(current!.Id);
        Assert.Multiple(() =>
        {
            Assert.That(stale, Is.Null);
            Assert.That(history, Has.Count.EqualTo(1));
            Assert.That(details!.Candidates.Select(x => x.SecId), Is.EqualTo(new[] { "B" }));
        });
    }

    [Test]
    public async Task CompletedRuns_DoNotReplaceNewerResultWithOutdatedSlot()
    {
        await using var database = new SharedMonitorTestData();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var created = await store.SaveMonitorAsync(new(0, "Out of order", Settings(CreditRating.AA, 17d, 25d), null, true));
        database.Add(created.Id);
        var monitor = (await store.GetMonitorAsync(created.Id, CancellationToken.None))!;
        var slot = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        var newest = await store.TrySaveCompletedRunAsync(created.Id, slot.AddMinutes(5), slot, slot.AddMinutes(6),
            [Candidate("A", 22)], monitor.UpdatedAt);
        var older = await store.TrySaveCompletedRunAsync(created.Id, slot, slot, slot.AddMinutes(7),
            [Candidate("B", 23)], monitor.UpdatedAt);
        var details = await store.GetRunDetailsAsync(newest!.Id);
        Assert.Multiple(() =>
        {
            Assert.That(older, Is.Null);
            Assert.That(details!.Candidates.Select(x => x.SecId), Is.EqualTo(new[] { "A" }));
        });
    }

    [Test]
    public async Task CompletedRuns_ConcurrentPublicationsKeepNewestSlot()
    {
        await using var database = new SharedMonitorTestData();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var created = await store.SaveMonitorAsync(new(0, "Concurrent snapshots", Settings(CreditRating.AA, 17d, 25d), null, true));
        database.Add(created.Id);
        var monitor = (await store.GetMonitorAsync(created.Id, CancellationToken.None))!;
        var slot = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
        await Task.WhenAll(
            store.TrySaveCompletedRunAsync(created.Id, slot, slot, slot.AddMinutes(6), [Candidate("A", 18)], monitor.UpdatedAt),
            store.TrySaveCompletedRunAsync(created.Id, slot.AddMinutes(5), slot, slot.AddMinutes(6), [Candidate("B", 21)], monitor.UpdatedAt));

        var history = await store.GetRunsAsync(created.Id, CancellationToken.None);
        var latest = await store.GetRunDetailsAsync(history[0].Id);
        Assert.Multiple(() =>
        {
            Assert.That(history[0].ScheduledSlot, Is.EqualTo(slot.AddMinutes(5)));
            Assert.That(latest!.Candidates.Select(x => x.SecId), Is.EqualTo(new[] { "B" }));
        });
    }

    [Test]
    public async Task Store_KeepsIndependentMonitorsAndFullHistorySnapshots()
    {
        await using var database = new SharedMonitorTestData();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var firstSettings = Settings(CreditRating.AA, 17d, 25d);
        var secondSettings = Settings(CreditRating.BBB, 22d, 25d);
        var first = await store.SaveMonitorAsync(new(0, "AA+ выше 17%", firstSettings, CreditRating.AAA, true));
        database.Add(first.Id);
        var second = await store.SaveMonitorAsync(new(0, "BBB–AA, 22–25%", secondSettings, CreditRating.AA, false));
        database.Add(second.Id);

        var scheduledSlot = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.FromHours(3));
        var started = await store.TryStartRunAsync(first.Id, scheduledSlot, scheduledSlot.AddSeconds(1));
        Assert.That(started, Is.Not.Null);

        var candidate = Candidate("RU000A10F504", 21.75d);
        await store.CompleteRunAsync(started!.Id, scheduledSlot.AddSeconds(15), [candidate]);
        var duplicate = await store.TryStartRunAsync(first.Id, scheduledSlot, scheduledSlot.AddSeconds(20));

        var savedFirst = await store.GetMonitorAsync(first.Id, CancellationToken.None);
        var savedSecond = await store.GetMonitorAsync(second.Id, CancellationToken.None);
        var history = await store.GetRunDetailsAsync(started.Id);
        var deleted = await store.DeleteMonitorAsync(first.Id, CancellationToken.None);
        var deletedMonitor = await store.GetMonitorAsync(first.Id, CancellationToken.None);
        var deletedHistory = await store.GetRunDetailsAsync(started.Id);

        Assert.Multiple(() =>
        {
            Assert.That(duplicate, Is.Null);
            Assert.That(savedFirst!.Settings, Is.EqualTo(firstSettings));
            Assert.That(savedFirst.MaximumRating, Is.EqualTo(CreditRating.AAA));
            Assert.That(savedSecond!.Settings, Is.EqualTo(secondSettings));
            Assert.That(savedSecond.IsActive, Is.False);
            Assert.That(history!.Run.Status, Is.EqualTo(RecommendationMonitorRunStatus.Completed));
            Assert.That(history.Candidates, Has.Count.EqualTo(1));
            Assert.That(history.Candidates[0].SecId, Is.EqualTo(candidate.SecId));
            Assert.That(history.Candidates[0].Ytm, Is.EqualTo(candidate.Ytm));
            Assert.That(history.Candidates[0].Calculation.CashFlows, Is.EqualTo(candidate.Calculation.CashFlows));
            Assert.That(deleted, Is.True);
            Assert.That(deletedMonitor, Is.Null);
            Assert.That(deletedHistory, Is.Null);
        });
    }

    [Test]
    public async Task Store_PersistsSharedSecurityExclusionsAndFailedRuns()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var exclusions = new ExcludedSecurityStore(database.ContextFactory);
        var monitor = await store.SaveMonitorAsync(new(0, "Тест", Settings(CreditRating.AA, 17d, 25d), null, true));
        var slot = new DateTimeOffset(2026, 12, 7, 9, 5, 0, TimeSpan.FromHours(3));
        var run = await store.TryStartRunAsync(monitor.Id, slot, slot.AddSeconds(1));

        await exclusions.SaveAsync(["RU000A10F504", "ru000a10f505"], CancellationToken.None);
        await store.FailRunAsync(run!.Id, slot.AddMinutes(1), "MOEX временно недоступен");

        var history = await store.GetRunsAsync(monitor.Id, CancellationToken.None);
        var failed = await store.GetRunDetailsAsync(run.Id);
        var savedExclusions = await exclusions.GetAsync(CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(savedExclusions, Is.EquivalentTo(new[] { "RU000A10F504", "RU000A10F505" }));
            Assert.That(history, Has.Count.EqualTo(1));
            Assert.That(failed!.Run.Status, Is.EqualTo(RecommendationMonitorRunStatus.Failed));
            Assert.That(failed.Run.Error, Is.EqualTo("MOEX временно недоступен"));
            Assert.That(failed.Candidates, Is.Empty);
        });
    }

    private static InvestmentStrategySettings Settings(CreditRating rating, double minimumYtm, double maximumYtm) => new(
        rating, 30, 730, 1_000d, 90, maximumYtm, minimumYtm);

    private static BondCandidate Candidate(string secId, double ytm) => new(
        secId,
        "TQCB",
        1,
        "Issuer",
        "RUB",
        ytm,
        1_002.5d,
        CreditRating.AA_plus,
        new DateOnly(2030, 1, 1),
        null,
        BondCouponType.Fixed,
        25_000d,
        new DateOnly(2030, 1, 1),
        BondYieldDateType.Maturity,
        new BondYieldCalculationDetails(
            new DateOnly(2026, 12, 7), 100.25d, 1_002.5d, 10d, 1_012.5d, 1_000d,
            [new BondYieldCashFlow(new DateOnly(2030, 1, 1), 1_000d, BondYieldCashFlowType.Redemption, false)]));
}
