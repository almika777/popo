using Popo.MarketData.Contracts;

namespace Popo.MarketData.HttpClients;

public interface ICbondClient
{
    Task<IReadOnlyList<CbondSecurityDto>> GetRatingsAsync(CancellationToken cancellationToken);
}

