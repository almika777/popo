using Popo.MarketData.Contracts;

namespace Popo.MarketData;

public interface ICurrencyRatesStore
{
    Task UpsertAsync(IReadOnlyCollection<CbrCurrencyRateDto> rates, CancellationToken cancellationToken);
}
