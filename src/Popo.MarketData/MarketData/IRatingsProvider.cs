namespace Popo.MarketData;

public interface IRatingsProvider
{
    Task<Dictionary<string, RatingsDto>> GetBondRatingsAsync(CancellationToken ct);
}