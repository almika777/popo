using Popo.Core.MarketData;
using Popo.Core;

namespace Popo.Recommendations;

public sealed class DefaultCashFlowProvider(ICashFlowInputsProvider inputs) : ICashFlowProvider
{
    public async Task<BondYieldSchedule?> GetYieldSchedule(BondYieldRequest request, CancellationToken ct)
    {
        var coupons = await inputs.GetCouponsAsync(request.SecId, request.Isin, ct);
        return DefaultBondYieldScheduleBuilder.TryBuild(request, coupons);
    }
}
