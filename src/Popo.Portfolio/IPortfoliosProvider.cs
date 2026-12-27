namespace Popo.Portfolio;

public sealed record PortfolioRecord(int Id, string Name);

public interface IPortfoliosProvider
{
    Task<IReadOnlyList<PortfolioRecord>> GetAsync(CancellationToken cancellationToken);
    Task<PortfolioRecord> AddAsync(string name, CancellationToken cancellationToken);
}
