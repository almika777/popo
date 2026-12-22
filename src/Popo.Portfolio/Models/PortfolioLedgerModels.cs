using Popo.Core.Enums;
using Popo.Portfolio;

namespace Popo.Portfolio.Models;

public sealed record UpsertPortfolioTradeRequest(
    string SecId,
    string BoardId,
    string CurrencyId,
    DateOnly TradeDate,
    TradeSide Side,
    int Quantity,
    double Price,
    double FaceValue,
    double AccruedInterestTotal,
    double CommissionPercent);

public sealed record UpsertMoneyMarketFundRequest(
    string SecId,
    double Quantity,
    double AveragePrice);

public sealed record MoneyMarketFundOptionResponse(string SecId, string BoardId, string Name);

public sealed record MoneyMarketFundsPageResponse(
    IReadOnlyList<MoneyMarketFundRecord> MoneyMarketFunds,
    IReadOnlyList<MoneyMarketFundOptionResponse> MoneyMarketFundOptions);
