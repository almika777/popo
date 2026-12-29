using Popo.MarketData.Bonds;
using Popo.Monitoring.Models;

namespace Popo.Monitoring.Services;

public sealed class RecommendationMonitorReferenceDataService(
    IBondsService bondsService,
    IBondsProvider bondsProvider)
{
    public async Task<RecommendationMonitorReferenceDataResponse> GetAsync(CancellationToken cancellationToken)
    {
        var tradingCurrencies = await bondsService.GetTradingCurrenciesAsync(cancellationToken);
        var faceUnits = await bondsService.GetFaceUnitsAsync(cancellationToken);
        var securities = await bondsProvider.GetSecuritiesAsync(cancellationToken);
        var issuers = securities.Where(x => x.EmitterId > 0 && !string.IsNullOrWhiteSpace(x.IssuerName))
            .GroupBy(x => x.EmitterId!.Value)
            .Select(group => new RecommendationMonitorIssuer(group.Key, group.First().IssuerName!))
            .OrderBy(x => x.Name).ToArray();
        return new RecommendationMonitorReferenceDataResponse(issuers, tradingCurrencies, faceUnits);
    }
}
