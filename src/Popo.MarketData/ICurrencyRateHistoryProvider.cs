using Popo.Core;

namespace Popo.MarketData;

public interface ICurrencyRateHistoryProvider
{
    /// <summary>Возвращает историю курсов до указанной даты включительно. Без даты возвращает всю историю.</summary>
    Task<IReadOnlyList<CurrencyRateRecord>> GetHistoryAsync(
        IReadOnlyCollection<string> currencyIds, DateOnly? through, IReadSnapshot? snapshot,
        CancellationToken cancellationToken);
}
