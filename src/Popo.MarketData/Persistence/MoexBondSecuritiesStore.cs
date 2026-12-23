using EFCore.BulkExtensions;
using Microsoft.EntityFrameworkCore;
using Popo.MarketData.Contracts.Iss;
using Popo.Storage;
using Popo.Storage.Entities.Moex;

namespace Popo.MarketData.Persistence;

public sealed class MoexBondSecuritiesStore(IDbContextFactory<PopoDbContext> factory) : IMoexBondSecuritiesStore
{
    public async Task UpsertAsync(IReadOnlyCollection<MoexBond> securities, CancellationToken cancellationToken)
    {
        var entities = securities.Select(bond => new MoexBondSecurityEntity
            {
                SecId = bond.SecId,
                ShortName = bond.ShortName,
                PrevWaPrice = bond.PrevWaPrice,
                YieldAtPrevWaPrice = bond.YieldAtPrevWaPrice,
                CouponValue = bond.CouponValue,
                NextCouponDate = bond.NextCouponDate,
                AccruedInt = bond.Accruedint,
                PrevPrice = bond.PrevPrice,
                LotSize = bond.LotSize,
                FaceValue = bond.FaceValue,
                BoardName = bond.BoardName,
                BoardId = bond.BoardId,
                Status = bond.Status,
                MatDate = bond.MatDate,
                Decimals = bond.Decimals,
                CouponPeriod = bond.CouponPeriod,
                IssueSize = bond.IssueSize,
                PrevLegalClosePrice = bond.PrevLegalClosePrice,
                PrevTradeDate = bond.PrevTradeDate,
                SecName = bond.Name,
                Remarks = bond.Remarks,
                MarketCode = bond.MarketCode,
                InstrId = bond.InstrId,
                SectorId = bond.SectorId,
                MinStep = bond.MinStep,
                FaceUnit = NormalizeCurrency(bond.FaceUnit),
                BuybackPrice = bond.BuybackPrice,
                BuybackDate = bond.BuybackDate,
                Isin = bond.Isin,
                LatName = bond.LatName,
                RegNumber = bond.RegNumber,
                CurrencyId = NormalizeCurrency(bond.CurrencyId),
                IssueSizePlaced = bond.IssueSizePlaced,
                ListLevel = bond.ListLevel,
                SecType = bond.SecType,
                CouponPercent = bond.CouponPercent,
                OfferDate = bond.OfferDate,
                SettleDate = bond.SettleDate,
                LotValue = bond.LotValue,
                FaceValueOnSettleDate = bond.FaceValueOnSettleDate,
                CallOptionDate = bond.CallOptionDate,
                PutOptionDate = bond.PutOptionDate,
                DateYieldFromIssuer = bond.DateYieldFromIssuer,
                BondType = bond.BondType,
                BondSubType = bond.BondSubType,
                Updated = DateTimeOffset.UtcNow
            }).ToList();
        await using var db = await factory.CreateDbContextAsync(cancellationToken);
        await db.BulkInsertOrUpdateAsync(entities, config =>
        {
            config.UpdateByProperties = [nameof(MoexBondSecurityEntity.SecId), nameof(MoexBondSecurityEntity.BoardId)];
        }, cancellationToken: cancellationToken);
    }

    private static string NormalizeCurrency(string currencyId) =>
        string.Equals(currencyId, "SUR", StringComparison.OrdinalIgnoreCase) ? "RUB" : currencyId;
}
