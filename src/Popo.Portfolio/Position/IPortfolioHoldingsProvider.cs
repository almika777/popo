using Popo.Portfolio;
using Popo.Portfolio.Position;
namespace Popo.Portfolio.Position;

public interface IPortfolioHoldingsProvider
{
    Task<IReadOnlyList<PortfolioHoldingRecord>> GetHoldingsAsync(DateOnly asOf, CancellationToken cancellationToken);
}
