using Microsoft.EntityFrameworkCore;
using Popo.Core;
using Popo.Storage;

namespace Popo.MarketData.Persistence;

public sealed class CurrencyRateHistoryProvider(IDbContextFactory<PopoDbContext> factory)
    : ICurrencyRateHistoryProvider
{
    public async Task<IReadOnlyList<CurrencyRateRecord>> GetHistoryAsync(
        IReadOnlyCollection<string> currencyIds, DateOnly? through, IReadSnapshot? snapshot,
        CancellationToken cancellationToken)
    {
        if (currencyIds.Count == 0) return [];

        if (snapshot is not null)
            return await LoadAsync(DatabaseReadSnapshot.GetContext(snapshot), currencyIds, through, cancellationToken);

        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        return await LoadAsync(db, currencyIds, through, cancellationToken);
    }

    private static async Task<IReadOnlyList<CurrencyRateRecord>> LoadAsync(
        PopoDbContext db, IReadOnlyCollection<string> currencyIds, DateOnly? through,
        CancellationToken cancellationToken)
    {
        var query = db.CurrencyRates.AsNoTracking().Where(x => currencyIds.Contains(x.CurrencyCode));
        if (through is { } date) query = query.Where(x => x.RateDate <= date);
        return await query.Select(x => new CurrencyRateRecord(x.CurrencyCode, x.RateDate, x.UnitRate))
            .ToListAsync(cancellationToken);
    }
}
