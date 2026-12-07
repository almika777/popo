namespace Popo.Core.Recommendations;

public interface IExcludedSecurityStore
{
    Task<string[]> GetAsync(CancellationToken cancellationToken);
    Task SaveAsync(string[] securityIds, CancellationToken cancellationToken);
}
