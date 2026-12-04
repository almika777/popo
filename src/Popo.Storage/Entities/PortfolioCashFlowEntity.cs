using Popo.Core.PortfolioReturns;

namespace Popo.Storage.Entities;

public sealed class PortfolioCashFlowEntity : IPortfolioOwned
{
    public int PortfolioId { get; set; } = 1;
    public Guid Id { get; set; }

    public DateOnly Date { get; set; }

    public PortfolioCashFlowType Type { get; set; }

    public double Amount { get; set; }

    public string Comment { get; set; } = string.Empty;
}
