using Popo.Core.Portfolio;

namespace Popo.Api.Services;

public sealed class PortfoliosService(IPortfoliosProvider provider)
{
    public Task<IReadOnlyList<PortfolioRecord>> GetAsync(CancellationToken cancellationToken)
        => provider.GetAsync(cancellationToken);

    public Task<PortfolioRecord> CreateAsync(string name, CancellationToken cancellationToken)
        => provider.AddAsync(name.Trim(), cancellationToken);
}
