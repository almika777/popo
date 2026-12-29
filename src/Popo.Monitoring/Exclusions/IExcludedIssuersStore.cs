namespace Popo.Monitoring;

public interface IExcludedIssuersStore
{
    Task<int[]> GetAsync(CancellationToken cancellationToken);
    Task SaveAsync(int[] issuerIds, CancellationToken cancellationToken);
}
