using Popo.Recommendations.Models;
using Popo.Core.Common;
using Popo.Recommendations;

namespace Popo.Recommendations.Services;

public sealed class CashRecommendationSettingsService(
    ICashInvestmentRecommendationStore store,
    IExcludedIssuersStore excludedIssuersStore)
{
    public Task UpdateExcludedIssuersAsync(int[] issuerIds, CancellationToken cancellationToken) =>
        excludedIssuersStore.SaveAsync(issuerIds, cancellationToken);

    public Task<IReadOnlyList<InvestmentStrategyPreset>> GetPresetsAsync(CancellationToken cancellationToken) =>
        store.GetPresetsAsync(cancellationToken);

    public Task<InvestmentStrategyPreset> CreatePresetAsync(
        InvestmentStrategyPresetRequest request,
        CancellationToken cancellationToken) =>
        store.SavePresetAsync(
            new InvestmentStrategyPreset(0, request.Name, request.Settings.ToDomain()), cancellationToken);

    public async Task<InvestmentStrategyPreset> UpdatePresetAsync(
        int id,
        InvestmentStrategyPresetRequest request,
        CancellationToken cancellationToken)
    {
        var current = await store.GetPresetAsync(id, cancellationToken)
            ?? throw new ApplicationResourceNotFoundException("Пресет не найден.");
        return await store.SavePresetAsync(
            current with { Name = request.Name, Settings = request.Settings.ToDomain() }, cancellationToken);
    }

    public async Task DeletePresetAsync(int id, CancellationToken cancellationToken)
    {
        if (!await store.DeletePresetAsync(id, cancellationToken))
            throw new ApplicationResourceNotFoundException("Пресет не найден.");
    }

}
