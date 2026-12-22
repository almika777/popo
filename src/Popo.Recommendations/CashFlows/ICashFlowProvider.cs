using Popo.Recommendations;

namespace Popo.Recommendations;

public interface ICashFlowProvider
{
    Task<BondYieldSchedule?> GetYieldSchedule(
        BondYieldRequest request,
        CancellationToken ct);
}
