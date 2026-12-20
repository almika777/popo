using Hangfire.Client;
using Hangfire.States;

namespace Popo.Api.Jobs.Jobs;

public sealed class RecommendationMonitorManualTriggerFilter : IClientFilter
{
    public const string JobParameterName = "Popo.RecommendationMonitor.IsManual";

    private const string ManualTriggerReason = "Triggered using recurring job manager";

    public int Order => 0;
    public bool AllowMultiple => false;

    public void OnCreating(CreatingContext context)
    {
        if (context.Job.Type == typeof(IRecommendationMonitorDispatcherJob)
            && context.Job.Method.Name == nameof(IRecommendationMonitorDispatcherJob.DispatchAsync)
            && context.InitialState is EnqueuedState { Reason: ManualTriggerReason })
        {
            context.SetJobParameter(JobParameterName, true);
        }
    }

    public void OnCreated(CreatedContext context)
    {
    }
}
