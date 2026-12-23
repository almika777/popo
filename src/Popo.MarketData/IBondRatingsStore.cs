using Popo.MarketData.Contracts;

namespace Popo.MarketData;

public interface IBondRatingsStore
{
    Task ReplaceAsync(IReadOnlyCollection<CbondSecurityDto> ratings, CancellationToken cancellationToken);
}
