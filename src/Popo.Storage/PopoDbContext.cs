using Microsoft.EntityFrameworkCore;
using Popo.Core.Enums;
using Popo.Core.Recommendations;
using Popo.Storage.Entities;
using Popo.Storage.Entities.Moex;

namespace Popo.Storage;

public sealed class PopoDbContext(DbContextOptions<PopoDbContext> options, PortfolioSelection? selection = null) : DbContext(options)
{
    private readonly PortfolioSelection _selection = selection ?? new PortfolioSelection();
    public int CurrentPortfolioId { get => _selection.Id; set => _selection.Id = value; }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AssignPortfolioToNewRecords();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AssignPortfolioToNewRecords();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void AssignPortfolioToNewRecords()
    {
        foreach (var entry in ChangeTracker.Entries<IPortfolioOwned>().Where(entry => entry.State == EntityState.Added))
            entry.Entity.PortfolioId = CurrentPortfolioId;
    }
    public DbSet<ClosedPositionSessionEntity> ClosedPositionSessions => Set<ClosedPositionSessionEntity>();
    public DbSet<PortfolioEntity> Portfolios => Set<PortfolioEntity>();
    public DbSet<DailyVolumeStatisticsEntity> DailyVolumeStatistics => Set<DailyVolumeStatisticsEntity>();
    public DbSet<SecInfoEntity> ActiveSecEntities => Set<SecInfoEntity>();
    public DbSet<MoexBondEntity> MoexBonds => Set<MoexBondEntity>();
    public DbSet<MoexBondSecurityEntity> MoexBondSecurities => Set<MoexBondSecurityEntity>();
    public DbSet<MoexHistoryYieldsEntity> MoexHistoryYieldsEntities => Set<MoexHistoryYieldsEntity>();
    public DbSet<MoexIndexHistoryEntity> MoexIndexHistories => Set<MoexIndexHistoryEntity>();
    public DbSet<MoexCouponsEntity> MoexCouponsEntities => Set<MoexCouponsEntity>();
    public DbSet<MoexAmortsEntity> MoexAmortsEntities => Set<MoexAmortsEntity>();
    public DbSet<MoexEmitentEntity> MoexEmitents => Set<MoexEmitentEntity>();
    public DbSet<BondRatingEntity> BondRatings => Set<BondRatingEntity>();
    public DbSet<CurrencyRateEntity> CurrencyRates => Set<CurrencyRateEntity>();
    public DbSet<PortfolioValuationEntity> PortfolioValuations => Set<PortfolioValuationEntity>();
    public DbSet<PortfolioCashFlowEntity> PortfolioCashFlows => Set<PortfolioCashFlowEntity>();
    public DbSet<PortfolioTradeEntity> PortfolioTrades => Set<PortfolioTradeEntity>();
    public DbSet<MoneyMarketFundEntity> MoneyMarketFunds => Set<MoneyMarketFundEntity>();
    public DbSet<InvestmentStrategySettingsEntity> InvestmentStrategySettings => Set<InvestmentStrategySettingsEntity>();
    public DbSet<ExcludedIssuersEntity> ExcludedIssuers => Set<ExcludedIssuersEntity>();
    public DbSet<ExcludedSecuritiesEntity> ExcludedSecurities => Set<ExcludedSecuritiesEntity>();
    public DbSet<RecommendationMonitorEntity> RecommendationMonitors => Set<RecommendationMonitorEntity>();
    public DbSet<RecommendationMonitorRunEntity> RecommendationMonitorRuns => Set<RecommendationMonitorRunEntity>();
    public DbSet<InitializationJobStateEntity> InitializationJobStates => Set<InitializationJobStateEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ExcludedIssuersEntity>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<ExcludedSecuritiesEntity>().Property(x => x.Id).ValueGeneratedNever();
        modelBuilder.Entity<RecommendationMonitorEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.SettingsJson).IsRequired();
            entity.HasIndex(x => x.IsActive);
        });
        modelBuilder.Entity<RecommendationMonitorRunEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.MonitorId, x.ScheduledSlot })
                .IsUnique()
                .HasFilter("\"IsManual\" = false");
            entity.Property(x => x.CandidatesJson).IsRequired();
            entity.HasOne(x => x.Monitor).WithMany().HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.ApplyConfiguration(new Configuration.ClosedPositionSessionConfiguration());
        modelBuilder.Entity<PortfolioTradeEntity>().HasQueryFilter(x => x.PortfolioId == CurrentPortfolioId);
        modelBuilder.Entity<PortfolioCashFlowEntity>().HasQueryFilter(x => x.PortfolioId == CurrentPortfolioId);
        modelBuilder.Entity<PortfolioValuationEntity>().HasQueryFilter(x => x.PortfolioId == CurrentPortfolioId);
        modelBuilder.Entity<MoneyMarketFundEntity>().HasQueryFilter(x => x.PortfolioId == CurrentPortfolioId);
        modelBuilder.Entity<ClosedPositionSessionEntity>().HasQueryFilter(x => x.PortfolioId == CurrentPortfolioId);
        modelBuilder.Entity<PortfolioEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.HasData(new PortfolioEntity { Id = 1, Name = "Основной" });
        });
        ConfigurePortfolioOwnership<PortfolioTradeEntity>(modelBuilder);
        ConfigurePortfolioOwnership<PortfolioCashFlowEntity>(modelBuilder);
        ConfigurePortfolioOwnership<PortfolioValuationEntity>(modelBuilder);
        ConfigurePortfolioOwnership<MoneyMarketFundEntity>(modelBuilder);
        ConfigurePortfolioOwnership<ClosedPositionSessionEntity>(modelBuilder);
        modelBuilder.Entity<DailyVolumeStatisticsEntity>().HasKey(x => x.SecId);
        modelBuilder.Entity<SecInfoEntity>().HasKey(x => x.SecId);
        modelBuilder.Entity<MoexBondEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Isin);
            entity.HasIndex(x => x.SecId).IsUnique();
        });
        modelBuilder.Entity<MoexBondSecurityEntity>().HasKey(x => new { x.SecId, x.BoardId });
        modelBuilder.Entity<MoexHistoryYieldsEntity>(entity =>
        {
            entity.HasKey(x => new { x.TradeDate, x.SecId, x.BoardId });
            entity.HasIndex(x => new { x.SecId, x.BoardId, x.TradeDate });
        });
        modelBuilder.Entity<MoexIndexHistoryEntity>(entity =>
        {
            entity.HasKey(x => new { x.SecId, x.TradeDate });
            entity.Property(x => x.Close).HasPrecision(28, 12);
        });
        modelBuilder.Entity<MoexCouponsEntity>(entity =>
        {
            entity.HasKey(x => new { x.SecId, x.CouponDate });
            entity.HasIndex(x => x.CouponDate).IsDescending();
        });
        modelBuilder.Entity<MoexAmortsEntity>(entity =>
        {
            entity.HasKey(x => new { x.SecId, x.AmortDate });
            entity.HasIndex(x => x.AmortDate).IsDescending();
        });
        modelBuilder.Entity<MoexEmitentEntity>().HasKey(x => x.Id);
        modelBuilder.Entity<BondRatingEntity>().HasKey(x => x.Isin);
        modelBuilder.Entity<CurrencyRateEntity>(entity =>
        {
            entity.HasKey(x => new { x.RateDate, x.CurrencyCode });
            entity.HasIndex(x => x.CurrencyCode);
        });
        modelBuilder.Entity<PortfolioValuationEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.PortfolioId, x.Date }).IsUnique();
            entity.Property(x => x.TotalValue).HasPrecision(20, 6);
        });
        modelBuilder.Entity<PortfolioCashFlowEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.Date);
            entity.Property(x => x.Amount).HasPrecision(20, 6);
        });
        modelBuilder.Entity<PortfolioTradeEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.TradeDate, x.SecId, x.BoardId });
            entity.Property(x => x.Quantity).HasPrecision(20, 6);
            entity.Property(x => x.Price).HasPrecision(20, 6);
            entity.Property(x => x.FaceValue).HasPrecision(20, 6).HasDefaultValue(1_000d);
            entity.Property(x => x.AccruedInterest).HasPrecision(20, 6);
            entity.Property(x => x.Commission).HasPrecision(20, 6);
        });
        modelBuilder.Entity<MoneyMarketFundEntity>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.PortfolioId, x.SecId, x.BoardId }).IsUnique();
        });
        modelBuilder.Entity<InvestmentStrategySettingsEntity>(entity =>
        {
            var defaults = Popo.Core.Recommendations.InvestmentStrategySettings.Defaults;
            entity.HasKey(x => x.Id);
            entity.HasData(new InvestmentStrategySettingsEntity
            {
                Id = 1,
                Name = "Основной",
                IsActive = true,
                MinimumRating = (Rating)defaults.MinimumRating,
                MinimumMaturityDays = defaults.MinimumMaturityDays,
                MaximumMaturityDays = defaults.MaximumMaturityDays,
                MinimumMedianDailyVolume = defaults.MinimumMedianDailyVolume,
                OfferWindowDays = defaults.OfferWindowDays,
                MaximumYtm = defaults.MaximumYtm,
                MinimumYtm = defaults.MinimumYtm,
                InstrumentType = defaults.InstrumentType,
                FaceUnit = defaults.FaceUnit,
                CurrencyId = defaults.CurrencyId,
                UpdatedAt = new DateTimeOffset(2026, 8, 15, 0, 0, 0, TimeSpan.Zero)
            });
        });
        modelBuilder.Entity<InitializationJobStateEntity>(entity =>
        {
            entity.HasKey(x => new { x.BootstrapVersion, x.JobKey });
            entity.Property(x => x.BootstrapVersion).HasMaxLength(32);
            entity.Property(x => x.JobKey).HasMaxLength(128);
            entity.Property(x => x.Phase).HasMaxLength(256);
            entity.Property(x => x.LastError).HasMaxLength(4000);
        });
        base.OnModelCreating(modelBuilder);
    }

    private static void ConfigurePortfolioOwnership<TEntity>(ModelBuilder modelBuilder) where TEntity : class, IPortfolioOwned
    {
        var entity = modelBuilder.Entity<TEntity>();
        entity.Property(x => x.PortfolioId).HasDefaultValue(1);
        entity.HasOne<PortfolioEntity>().WithMany().HasForeignKey(x => x.PortfolioId).OnDelete(DeleteBehavior.Restrict);
    }
}
