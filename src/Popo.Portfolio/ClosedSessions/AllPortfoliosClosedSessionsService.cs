using Popo.Portfolio;
using Popo.Storage;
namespace Popo.Portfolio.ClosedSessions;

public sealed class AllPortfoliosClosedSessionsService(
    IPortfoliosProvider portfolios,
    IPortfolioSelection selection,
    ClosedPositionSessionsService calculator)
{
    public async Task<int> RecalculateAsync(CancellationToken cancellationToken)
    {
        var originalId = selection.Id;
        var count = 0;
        var failures = new List<Exception>();
        try
        {
            foreach (var portfolio in await portfolios.GetAsync(cancellationToken))
            {
                selection.Id = portfolio.Id;
                try
                {
                    count += await calculator.RecalculateAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    failures.Add(new InvalidOperationException($"Не удалось пересчитать портфель {portfolio.Id}.", exception));
                }
            }
            if (failures.Count > 0)
                throw new AggregateException("Не удалось пересчитать некоторые портфели.", failures);
            return count;
        }
        finally
        {
            selection.Id = originalId;
        }
    }
}
