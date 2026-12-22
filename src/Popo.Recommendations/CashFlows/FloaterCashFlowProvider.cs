using Popo.Core.MarketData;
using Popo.Core;

namespace Popo.Recommendations;

public sealed class FloaterCashFlowProvider(ICashFlowInputsProvider inputs) : ICashFlowProvider
{
    public async Task<BondYieldSchedule?> GetYieldSchedule(BondYieldRequest request, CancellationToken ct)
    {
        var coupons = await inputs.GetCouponsAsync(request.SecId, request.Isin, ct);
        return FloaterBondYieldScheduleBuilder.TryBuild(request, coupons);
    }
}
