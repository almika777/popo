using Popo.MarketData;
using Popo.Storage;
using Microsoft.EntityFrameworkCore;
using Popo.Core.Enums;
using Popo.Recommendations;
using Popo.Storage.Entities;

namespace Popo.Recommendations.Persistence;

public sealed class InvestmentStrategySettingsStore(IDbContextFactory<PopoDbContext> dbContextFactory)
    : ICashInvestmentRecommendationStore
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<InvestmentStrategyPreset>> GetPresetsAsync(CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.InvestmentStrategySettings
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .Select(x => new InvestmentStrategyPreset(x.Id, x.Name, ToDomain(x)))
            .ToListAsync(cancellationToken);
    }

    public async Task<InvestmentStrategyPreset?> GetPresetAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.InvestmentStrategySettings.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);
        return entity is null
            ? null
            : new InvestmentStrategyPreset(entity.Id, entity.Name, ToDomain(entity));
    }

    public async Task<InvestmentStrategyPreset> SavePresetAsync(InvestmentStrategyPreset preset,
        CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entity = preset.Id == 0
            ? new InvestmentStrategySettingsEntity
                { Id = (await db.InvestmentStrategySettings.MaxAsync(x => (int?)x.Id, cancellationToken) ?? 0) + 1 }
            : await db.InvestmentStrategySettings.AsTracking().SingleAsync(x => x.Id == preset.Id, cancellationToken);
        if (preset.Id == 0) db.InvestmentStrategySettings.Add(entity);
        entity.Name = preset.Name;
        Apply(entity, preset.Settings);
        await db.SaveChangesAsync(cancellationToken);
        return new InvestmentStrategyPreset(entity.Id, entity.Name, ToDomain(entity));
    }

    public async Task<bool> DeletePresetAsync(int id, CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.InvestmentStrategySettings.Where(x => x.Id == id)
            .ExecuteDeleteAsync(cancellationToken) > 0;
    }

    internal static void Apply(InvestmentStrategySettingsEntity entity, InvestmentStrategySettings settings)
    {
        entity.MinimumRating = (Rating)settings.MinimumRating;
        entity.MinimumMaturityDays = settings.MinimumMaturityDays;
        entity.MaximumMaturityDays = settings.MaximumMaturityDays;
        entity.MinimumMedianDailyVolume = settings.MinimumMedianDailyVolume;
        entity.OfferWindowDays = settings.OfferWindowDays;
        entity.MaximumYtm = settings.MaximumYtm;
        entity.MinimumYtm = settings.MinimumYtm;
        entity.InstrumentType = settings.InstrumentType;
        entity.FaceUnit = settings.FaceUnit;
        entity.CurrencyId = settings.CurrencyId;
        entity.UpdatedAt = DateTimeOffset.UtcNow;
    }

    internal static InvestmentStrategySettings ToDomain(InvestmentStrategySettingsEntity entity) => new(
        (CreditRating)entity.MinimumRating, entity.MinimumMaturityDays, entity.MaximumMaturityDays,
        entity.MinimumMedianDailyVolume,
        entity.OfferWindowDays,
        entity.MaximumYtm, entity.MinimumYtm, entity.InstrumentType, entity.FaceUnit, entity.CurrencyId);
}
