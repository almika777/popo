using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts;
using Popo.Storage;
using Popo.Storage.Entities;

namespace Popo.MarketData.Persistence;

public sealed class CurrencyRatesStore(IDbContextFactory<PopoDbContext> factory) : ICurrencyRatesStore
{
    public async Task UpsertAsync(IReadOnlyCollection<CbrCurrencyRateDto> rates, CancellationToken cancellationToken)
    {
        var entities = rates.Select(x => new CurrencyRateEntity
        {
            RateDate = x.RateDate, CurrencyCode = x.CurrencyCode, Name = x.Name,
            Nominal = x.Nominal, Value = x.Value, UnitRate = x.UnitRate
        }).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities, config =>
        {
            config.UpdateByProperties = [nameof(CurrencyRateEntity.RateDate), nameof(CurrencyRateEntity.CurrencyCode)];
        }, cancellationToken: cancellationToken);
    }
}
