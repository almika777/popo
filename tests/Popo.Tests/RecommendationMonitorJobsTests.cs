using Popo.Core.Enums;
using Popo.MarketData;
using Popo.Recommendations.Jobs;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Popo.Api.Jobs;
using Popo.Core.Common;
using Popo.Recommendations;
using Popo.Recommendations.Monitoring;
using Popo.Api.Jobs.Jobs;

namespace Popo.Tests;

[TestFixture]
public sealed class RecommendationMonitorJobsTests
{
    [Test]
    public async Task Dispatcher_EnqueuesActiveMonitorsWhenTriggeredOutsideScheduledWindow()
    {
        var localTime = new DateTimeOffset(2026, 12, 7, 22, 5, 0, TimeSpan.FromHours(3));
        var queue = new FakeMonitorQueue();
        var dispatcher = CreateDispatcherJob(
            new FakeMonitorStore([1]),
            queue,
            new FixedTimeProvider(localTime.ToUniversalTime()),
            NullLogger<RecommendationMonitorDispatcherJob>.Instance);

        await dispatcher.DispatchAsync(CancellationToken.None);

        Assert.That(queue.Jobs, Has.Count.EqualTo(1));
        Assert.That(queue.Jobs[0].MonitorId, Is.EqualTo(1));
    }

    [Test]
    public void Dispatcher_ContinuesWhenEnqueueForOneMonitorFails()
    {
        var localTime = new DateTimeOffset(2026, 12, 7, 9, 10, 0, TimeSpan.FromHours(3));
        var queue = new FakeMonitorQueue(failingMonitorId: 1);
        var dispatcher = CreateDispatcherJob(
            new FakeMonitorStore([1, 2]),
            queue,
            new FixedTimeProvider(localTime.ToUniversalTime()),
            NullLogger<RecommendationMonitorDispatcherJob>.Instance);

        Assert.ThrowsAsync<AggregateException>(async () => await dispatcher.DispatchAsync(CancellationToken.None));

        Assert.That(queue.AttemptedMonitorIds, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(queue.Jobs.Select(x => x.MonitorId), Is.EqualTo(new[] { 2 }));
    }

    [Test]
    public void Dispatcher_CalculatesOneFiveMinuteSlotFromCurrentTime()
    {
        var now = new DateTimeOffset(2026, 12, 7, 9, 12, 34, TimeSpan.FromHours(3));

        var slot = RecommendationMonitorSchedule.GetScheduledSlot(now);

        Assert.That(slot, Is.EqualTo(new DateTimeOffset(2026, 12, 7, 6, 10, 0, TimeSpan.Zero)));
    }

    [Test]
    public async Task RunJob_StoresTheCompleteCandidateSnapshotForItsOwnCriteria()
    {
        var settings = new InvestmentStrategySettings(CreditRating.BBB, 30, 730, 1_000d, 90, 25d, 22d);
        var monitor = new RecommendationMonitor(3, "BBB–AA 22–25%", settings, CreditRating.AA, true);
        var run = new RecommendationMonitorRun(
            19, 3, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow,
            RecommendationMonitorRunStatus.Completed, null, 2);
        var store = new FakeMonitorStore([3], monitor, run);
        var calculation = new FakeCalculationService([Candidate("BOND-1"), Candidate("BOND-2")]);
        var job = CreateRunJob(
            store,
            calculation,
            new FixedTimeProvider(DateTimeOffset.UtcNow),
            NullLogger<RecommendationMonitorRunJob>.Instance);

        await job.RunAsync(3, run.ScheduledSlot, false, CancellationToken.None);

        Assert.That(calculation.Settings, Is.EqualTo(settings));
        Assert.That(calculation.MaximumRating, Is.EqualTo(CreditRating.AA));
        Assert.That(store.CompletedRunId, Is.EqualTo(run.Id));
        Assert.That(store.CompletedCandidates!.Select(candidate => candidate.SecId), Is.EqualTo(new[] { "BOND-1", "BOND-2" }));
        Assert.That(store.FailedError, Is.Null);
    }

    [Test]
    public void RunJob_DoesNotPersistCalculationFailure()
    {
        var monitor = new RecommendationMonitor(3, "Monitor", InvestmentStrategySettings.Defaults, null, true);
        var store = new FakeMonitorStore([3], monitor);
        var job = CreateRunJob(
            store,
            new FakeCalculationService(new InvalidOperationException("MOEX unavailable")),
            new FixedTimeProvider(DateTimeOffset.UtcNow),
            NullLogger<RecommendationMonitorRunJob>.Instance);

        Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await job.RunAsync(3, DateTimeOffset.UtcNow, false, CancellationToken.None));

        Assert.That(store.CompletedRunId, Is.Null);
        Assert.That(store.FailedError, Is.Null);
        Assert.That(store.CompletedCandidates, Is.Null);
    }

    [Test]
    public void RunJob_PropagatesCancellation()
    {
        var monitor = new RecommendationMonitor(3, "Monitor", InvestmentStrategySettings.Defaults, null, true);
        var store = new FakeMonitorStore([3], monitor);
        var job = CreateRunJob(
            store, new FakeCalculationService(new OperationCanceledException()),
            new FixedTimeProvider(DateTimeOffset.UtcNow), NullLogger<RecommendationMonitorRunJob>.Instance);

        Assert.ThrowsAsync<OperationCanceledException>(async () =>
            await job.RunAsync(3, DateTimeOffset.UtcNow, false, CancellationToken.None));
        Assert.That(store.CompletedCandidates, Is.Null);
    }

    private static RecommendationMonitorDispatcherJob CreateDispatcherJob(
        IRecommendationMonitorStore store, IRecommendationMonitorJobEnqueuer queue, TimeProvider time,
        Microsoft.Extensions.Logging.ILogger<RecommendationMonitorDispatcherJob> logger) =>
        new(new RecommendationMonitorDispatcher(store, queue, NullLogger<RecommendationMonitorDispatcher>.Instance), time);

    private static RecommendationMonitorRunJob CreateRunJob(
        IRecommendationMonitorStore store, IRecommendationMonitorCalculationService calculation, TimeProvider time,
        Microsoft.Extensions.Logging.ILogger<RecommendationMonitorRunJob> logger) =>
        new(new RecommendationMonitorRunner(store, calculation, time, NullLogger<RecommendationMonitorRunner>.Instance));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeMonitorQueue(int? failingMonitorId = null) : IRecommendationMonitorJobEnqueuer
    {
        public List<(int MonitorId, DateTimeOffset ScheduledSlot)> Jobs { get; } = [];
        public List<int> AttemptedMonitorIds { get; } = [];

        public void Enqueue(int monitorId, DateTimeOffset scheduledSlot, bool isManual)
        {
            AttemptedMonitorIds.Add(monitorId);
            if (monitorId == failingMonitorId)
                throw new InvalidOperationException("Queue unavailable");
            Jobs.Add((monitorId, scheduledSlot));
        }
    }

    private sealed class FakeMonitorStore(
        int[] activeIds,
        RecommendationMonitor? monitor = null,
        RecommendationMonitorRun? run = null) : IRecommendationMonitorStore
    {
        public long? CompletedRunId { get; private set; }
        public IReadOnlyList<BondCandidate>? CompletedCandidates { get; private set; }
        public string? FailedError { get; private set; }

        public Task<IReadOnlyList<int>> GetActiveMonitorIdsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<int>>(activeIds);
        public Task<IReadOnlyList<RecommendationMonitor>> GetMonitorsAsync(CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<RecommendationMonitor?> GetMonitorAsync(int monitorId, CancellationToken cancellationToken) => Task.FromResult(monitor?.Id == monitorId ? monitor : null);
        public Task<RecommendationMonitor> SaveMonitorAsync(RecommendationMonitor monitor, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public Task<bool> DeleteMonitorAsync(int monitorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<bool> SetActiveAsync(int monitorId, bool isActive, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<RecommendationMonitorRun?> TryStartRunAsync(int monitorId, DateTimeOffset scheduledSlot, DateTimeOffset startedAt, CancellationToken cancellationToken = default, bool isManual = false) => Task.FromResult(run);
        public Task<RecommendationMonitorRun?> TrySaveCompletedRunAsync(int monitorId, DateTimeOffset scheduledSlot, DateTimeOffset startedAt, DateTimeOffset completedAt, IReadOnlyList<BondCandidate> candidates, DateTimeOffset expectedMonitorUpdatedAt, CancellationToken cancellationToken = default, bool isManual = false) { CompletedRunId = run?.Id; CompletedCandidates = candidates; return Task.FromResult(run); }
        public Task CompleteRunAsync(long runId, DateTimeOffset completedAt, IReadOnlyList<BondCandidate> candidates, CancellationToken cancellationToken = default) { CompletedRunId = runId; CompletedCandidates = candidates; return Task.CompletedTask; }
        public Task FailRunAsync(long runId, DateTimeOffset completedAt, string error, CancellationToken cancellationToken = default) { FailedError = error; return Task.CompletedTask; }
        public Task<IReadOnlyList<RecommendationMonitorRun>> GetRunsAsync(int monitorId, CancellationToken cancellationToken) => throw new NotImplementedException();
        public Task<RecommendationMonitorRunDetails?> GetRunDetailsAsync(long runId, CancellationToken cancellationToken = default) => throw new NotImplementedException();
    }

    private sealed class FakeCalculationService : IRecommendationMonitorCalculationService
    {
        private readonly IReadOnlyList<BondCandidate>? _candidates;
        private readonly Exception? _exception;
        public InvestmentStrategySettings? Settings { get; private set; }
        public CreditRating? MaximumRating { get; private set; }

        public FakeCalculationService(IReadOnlyList<BondCandidate> candidates) => _candidates = candidates;
        public FakeCalculationService(Exception exception) => _exception = exception;

        public Task<IReadOnlyList<BondCandidate>> GetRecommendationsAsync(
            InvestmentStrategySettings settings,
            CreditRating? maximumRating,
            CancellationToken cancellationToken)
        {
            Settings = settings;
            MaximumRating = maximumRating;
            if (_exception is not null) throw _exception;
            return Task.FromResult(_candidates!);
        }
    }

    private static BondCandidate Candidate(string secId) => new(
        secId, "TQCB", 1, "Issuer", "RUB", 23d, 1_000d, CreditRating.A, new DateOnly(2030, 1, 1), null,
        BondCouponType.Fixed, 10_000d, new DateOnly(2030, 1, 1), BondYieldDateType.Maturity,
        new BondYieldCalculationDetails(new DateOnly(2026, 12, 7), 100d, 1_000d, 0d, 1_000d, 1_000d, []));
}
