namespace Popo.Recommendations;

public interface IExcludedIssuersStore
{
    Task<int[]> GetAsync(CancellationToken cancellationToken);
    Task SaveAsync(int[] issuerIds, CancellationToken cancellationToken);
}
