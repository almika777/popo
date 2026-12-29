using Popo.Monitoring;

namespace Popo.Monitoring;

public interface ICashFlowProvider
{
    Task<BondYieldSchedule?> GetYieldSchedule(
        BondYieldRequest request,
        CancellationToken ct);
}
