using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.Recommendations;
using Popo.Storage.Entities;

namespace Popo.Recommendations.Persistence;

public sealed class ExcludedIssuersStore(IDbContextFactory<PopoDbContext> contextFactory) : IExcludedIssuersStore
{
    public async Task<int[]> GetAsync(CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var saved = await db.ExcludedIssuers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, cancellationToken);
        if (saved is not null) return saved.IssuerIds;

        var previousLists = await db.InvestmentStrategySettings.AsNoTracking()
            .Select(x => x.ExcludedIssuerIds).ToListAsync(cancellationToken);
        return previousLists.SelectMany(x => x).Distinct().Order().ToArray();
    }

    public async Task SaveAsync(int[] issuerIds, CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var saved = await db.ExcludedIssuers.AsTracking().SingleOrDefaultAsync(x => x.Id == 1, cancellationToken);
        if (saved is null)
        {
            saved = new ExcludedIssuersEntity { Id = 1 };
            db.ExcludedIssuers.Add(saved);
        }
        saved.IssuerIds = issuerIds.Distinct().Order().ToArray();
        await db.SaveChangesAsync(cancellationToken);
    }
}
