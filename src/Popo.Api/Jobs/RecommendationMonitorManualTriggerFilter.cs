using Hangfire.States;

namespace Popo.Api.Jobs.Jobs;

public sealed class RecommendationMonitorManualTriggerFilter : IElectStateFilter
{
    public const string JobParameterName = "Popo.RecommendationMonitor.IsManual";

    private const string ManualTriggerReason = "Triggered using recurring job manager";

    public int Order => 0;
    public bool AllowMultiple => false;

    public void OnStateElection(ElectStateContext context)
    {
        if (context.BackgroundJob.Job.Type == typeof(IRecommendationMonitorDispatcherJob)
            && context.BackgroundJob.Job.Method.Name == nameof(IRecommendationMonitorDispatcherJob.DispatchAsync)
            && context.CandidateState is EnqueuedState { Reason: ManualTriggerReason })
        {
            context.SetJobParameter(JobParameterName, true);
        }
    }
}
