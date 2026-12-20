using Hangfire;
using Hangfire.Common;
using NUnit.Framework;
using Popo.Api.Jobs;

namespace Popo.Tests;

[TestFixture]
public sealed class RecurringJobsSchedulerTests
{
    [Test]
    public void Schedule_and_remove_use_the_injected_recurring_job_manager()
    {
        var manager = new RecordingRecurringJobManager();
        var scheduler = new RecurringJobsScheduler(manager);

        scheduler.RemoveAll();
        scheduler.ScheduleAll();

        Assert.That(manager.RemovedJobIds, Does.Contain("RecommendationMonitorDispatcherJob"));
        Assert.That(manager.AddedJobIds, Does.Contain("RecommendationMonitorDispatcherJob"));
        Assert.That(manager.AddedJobIds, Does.Contain("IMoexBondUpdateJob"));
        Assert.That(manager.CronExpressions["RecommendationMonitorDispatcherJob"], Is.EqualTo("*/5 9-21 * * *"));
    }

    private sealed class RecordingRecurringJobManager : IRecurringJobManager
    {
        public List<string> AddedJobIds { get; } = [];

        public List<string> RemovedJobIds { get; } = [];

        public Dictionary<string, string> CronExpressions { get; } = [];

        public void AddOrUpdate(string recurringJobId, Job job, string cronExpression, RecurringJobOptions options)
        {
            AddedJobIds.Add(recurringJobId);
            CronExpressions[recurringJobId] = cronExpression;
        }

        public void Trigger(string recurringJobId)
        {
        }

        public void RemoveIfExists(string recurringJobId) => RemovedJobIds.Add(recurringJobId);
    }
}
