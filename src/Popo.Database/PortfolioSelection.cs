namespace Popo.Storage;

public sealed class PortfolioSelection : IPortfolioSelection
{
    public int Id { get; set; } = 1;
}

public interface IPortfolioSelection
{
    int Id { get; set; }
}
