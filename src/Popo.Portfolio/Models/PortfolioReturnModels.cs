using Popo.Core.Enums;
using Popo.Portfolio.Returns;
using Popo.Portfolio;

namespace Popo.Portfolio.Models;

public sealed record UpsertPortfolioValuationRequest(
    DateOnly Date,
    double TotalValue,
    string? Comment);

public sealed record UpsertPortfolioCashFlowRequest(
    DateOnly Date,
    PortfolioCashFlowType Type,
    double Amount,
    string? Comment);

public sealed record PortfolioPageResponse(
    IReadOnlyList<PortfolioValuationRecord> Valuations,
    IReadOnlyList<PortfolioCashFlowRecord> CashFlows,
    PortfolioSummaryRecord Summary);
