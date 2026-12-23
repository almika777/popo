using Popo.Recommendations.Models;
using Popo.MarketData.Bonds;
using Popo.Recommendations;

namespace Popo.Recommendations.Services;

public sealed class CashRecommendationsPageService(
    ICashInvestmentRecommendationStore store,
    IBondsService bondsService,
    IBondsProvider bondsProvider,
    IExcludedIssuersStore excludedIssuersStore)
{
    /// <summary>Параллельно загружает пресеты и валюты фильтров, затем собирает ответ страницы рекомендаций.</summary>
    /// <param name="cancellationToken">Токен отмены запроса.</param>
    /// <returns>Пресеты стратегии, валюты торгов и валюты номинала.</returns>
    public async Task<CashRecommendationsPageResponse> GetAsync(CancellationToken cancellationToken)
    {
        var presetsTask = store.GetPresetsAsync(cancellationToken);
        var tradingCurrenciesTask = bondsService.GetTradingCurrenciesAsync(cancellationToken);
        var faceUnitsTask = bondsService.GetFaceUnitsAsync(cancellationToken);
        var securitiesTask = bondsProvider.GetSecuritiesAsync(cancellationToken);
        var excludedTask = excludedIssuersStore.GetAsync(cancellationToken);
        await Task.WhenAll(presetsTask, tradingCurrenciesTask, faceUnitsTask, securitiesTask, excludedTask);

        return new CashRecommendationsPageResponse(
            (await presetsTask).Select(CashInvestmentRecommendationApiMapper.ToResponse).ToArray(),
            await tradingCurrenciesTask,
            await faceUnitsTask,
            (await securitiesTask).Where(x => x.EmitterId > 0 && !string.IsNullOrWhiteSpace(x.IssuerName))
                .GroupBy(x => x.EmitterId!.Value)
                .Select(group => new RecommendationIssuer(group.Key, group.First().IssuerName!))
                .OrderBy(x => x.Name).ToArray(),
            await excludedTask);
    }
}
