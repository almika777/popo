using NUnit.Framework;
using Popo.Core.Recommendations;
using Popo.Core.Recommendations.Monitoring;
using Popo.Storage.Providers;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class RecommendationMonitorStoreTests
{
    [Test]
    public async Task Store_KeepsIndependentMonitorsAndFullHistorySnapshots()
    {
        await using var database = await TestDatabase.CreateIsolatedAsync();
        var store = new RecommendationMonitorStore(database.ContextFactory);
        var firstSettings = Settings(CreditRating.AA, 17d, 25d);
        var secondSettings = Settings(CreditRating.BBB, 22d, 25d);
        var first = await store.SaveMonitorAsync(new(0, "AA+ выше 17%", firstSettings, CreditRating.AAA, true));
        var second = await store.SaveMonitorAsync(new(0, "BBB–AA, 22–25%", secondSettings, CreditRating.AA, false));

        var scheduledSlot = new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.FromHours(3));
        var started = await store.TryStartRunAsync(first.Id, scheduledSlot, scheduledSlot.AddSeconds(1));
        Assert.That(started, Is.Not.Null);

        var candidate = Candidate("RU000A10F504", 21.75d);
        await store.CompleteRunAsync(started!.Id, scheduledSlot.AddSeconds(15), [candidate]);
        var duplicate = await store.TryStartRunAsync(first.Id, scheduledSlot, scheduledSlot.AddSeconds(20));

        var savedFirst = await store.GetMonitorAsync(first.Id, CancellationToken.None);
        var savedSecond = await store.GetMonitorAsync(second.Id, CancellationToken.None);
        var history = await store.GetRunDetailsAsync(started.Id);
        var archived = await store.DeleteMonitorAsync(first.Id, CancellationToken.None);
        var archivedMonitor = await store.GetMonitorAsync(first.Id, CancellationToken.None);
        var preservedHistory = await store.GetRunDetailsAsync(started.Id);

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
            Assert.That(archived, Is.True);
            Assert.That(archivedMonitor!.IsDeleted, Is.True);
            Assert.That(archivedMonitor.IsActive, Is.False);
            Assert.That(preservedHistory!.Candidates[0].SecId, Is.EqualTo(candidate.SecId));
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
