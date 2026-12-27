using Popo.Core.Enums;
using Popo.Portfolio.Models;

namespace Popo.Portfolio;

public sealed record PortfolioTrade(
    string SecId,
    string BoardId,
    string CurrencyId,
    DateOnly TradeDate,
    TradeSide Side,
    int Quantity,
    double Price,
    double FaceValue = 1_000,
    double AccruedInterest = 0,
    double CommissionPercent = 0)
{
    public Guid? Id { get; init; }

    public static PortfolioTrade FromRequest(UpsertPortfolioTradeRequest request) =>
        new(request.SecId.Trim(), request.BoardId.Trim(), request.CurrencyId.Trim(), request.TradeDate,
            request.Side, request.Quantity, request.Price, request.FaceValue,
            request.AccruedInterestTotal / request.Quantity, request.CommissionPercent);

    public double CleanAmount => Quantity * Price;
    public double AccruedInterestAmount => Quantity * AccruedInterest;
    public double GrossAmount => TradeSettlementCalculator.Calculate(Side, Quantity, Price, AccruedInterest, CommissionPercent).GrossAmount;
    public double CommissionAmount => TradeSettlementCalculator.Calculate(Side, Quantity, Price, AccruedInterest, CommissionPercent).CommissionAmount;
    /// <summary>Сумма расчёта с учётом НКД и комиссии без знака направления; калькулятор меняет знак для покупки.</summary>
    public double Amount => TradeSettlementCalculator.Calculate(Side, Quantity, Price, AccruedInterest, CommissionPercent).NetAmount;
}

public sealed record PortfolioTradeRecord(
    Guid Id,
    string SecId,
    string BoardId,
    string CurrencyId,
    DateOnly TradeDate,
    TradeSide Side,
    int Quantity,
    double Price,
    double FaceValue,
    double AccruedInterest,
    double Commission,
    double CommissionPercent,
    double Amount,
    string ShortName = "");

public sealed record PortfolioHoldingRecord(
    string SecId,
    string BoardId,
    string CurrencyId,
    double Quantity);

public sealed record PortfolioSummaryRecord(
    DateOnly AsOf,
    double TotalValueRub,
    double PositionsValueRub,
    double MoneyMarketFundsValueRub);
