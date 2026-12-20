namespace Popo.Api.Jobs.Jobs;

public interface IHangfireJob
{
    Task UpdateAsync(CancellationToken ct = default);
}
