namespace Popo.Recommendations;

public sealed record InvestmentStrategyPreset(int Id, string Name, InvestmentStrategySettings Settings);

public interface ICashInvestmentRecommendationStore
{
    /// <summary>Возвращает сохранённые пресеты инвестиционной стратегии.</summary>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    /// <returns>Список пресетов с их настройками.</returns>
    Task<IReadOnlyList<InvestmentStrategyPreset>> GetPresetsAsync(CancellationToken cancellationToken);
    Task<InvestmentStrategyPreset?> GetPresetAsync(int id, CancellationToken cancellationToken);
    Task<InvestmentStrategyPreset> SavePresetAsync(InvestmentStrategyPreset preset, CancellationToken cancellationToken);
    Task<bool> DeletePresetAsync(int id, CancellationToken cancellationToken);
}
