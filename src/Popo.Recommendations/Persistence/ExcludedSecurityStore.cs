using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.Recommendations;
using Popo.Storage.Entities;

namespace Popo.Recommendations.Persistence;

public sealed class ExcludedSecurityStore(IDbContextFactory<PopoDbContext> contextFactory) : IExcludedSecurityStore
{
    public async Task<string[]> GetAsync(CancellationToken cancellationToken)
    {
        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ExcludedSecurities.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, cancellationToken);
        return entity?.SecurityIds ?? [];
    }

    public async Task SaveAsync(string[] securityIds, CancellationToken cancellationToken)
    {
        var normalized = securityIds
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        await using var db = await contextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.ExcludedSecurities.AsTracking().SingleOrDefaultAsync(x => x.Id == 1, cancellationToken);
        if (entity is null)
        {
            entity = new ExcludedSecuritiesEntity { Id = 1 };
            db.ExcludedSecurities.Add(entity);
        }

        entity.SecurityIds = normalized;
        await db.SaveChangesAsync(cancellationToken);
    }
}
