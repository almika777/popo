using Popo.Core.MarketData;
using Popo.Core;

namespace Popo.Recommendations;


public sealed class AmortizingCashFlowProvider(ICashFlowInputsProvider inputs) : ICashFlowProvider
{
    public async Task<BondYieldSchedule?> GetYieldSchedule(BondYieldRequest request, CancellationToken ct)
    {
        var coupons = await inputs.GetCouponsAsync(request.SecId, request.Isin, ct);
        var principals = await inputs.GetPrincipalsAsync(request.SecId, request.Isin, ct);
        return AmortizingBondYieldScheduleBuilder.TryBuild(request, coupons, principals);
    }
}
