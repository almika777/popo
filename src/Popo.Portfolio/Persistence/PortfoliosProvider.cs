using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.Portfolio;
using Popo.Storage.Entities;

namespace Popo.Portfolio.Persistence;

public sealed class PortfoliosProvider(IDbContextFactory<PopoDbContext> contextFactory) : IPortfoliosProvider
{
    public async Task<IReadOnlyList<PortfolioRecord>> GetAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        return await context.Portfolios.OrderBy(x => x.Id).Select(x => new PortfolioRecord(x.Id, x.Name)).ToListAsync(cancellationToken);
    }

    public async Task<PortfolioRecord> AddAsync(string name, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = new PortfolioEntity { Name = name };
        context.Portfolios.Add(entity);
        await context.SaveChangesAsync(cancellationToken);
        return new PortfolioRecord(entity.Id, entity.Name);
    }
}
