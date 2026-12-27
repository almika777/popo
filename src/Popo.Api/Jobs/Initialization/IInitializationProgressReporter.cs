using Popo.MarketData.Synchronization;

namespace Popo.Api.Jobs.Initialization;

public interface IInitializationProgressReporter : IMarketSyncProgress
{
    void Begin(string jobKey);

    void End();
}
