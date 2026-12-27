namespace Popo.MarketData.Bonds;

public sealed class BondsService(IBondsProvider bondsProvider) : IBondsService
{
    public Task<IReadOnlyList<BondSearchResult>> SearchAsync(
        string query,
        CancellationToken cancellationToken)
        => bondsProvider.SearchAsync(query.Trim(), cancellationToken);

    public Task<IReadOnlyList<BondFaceValueResult>> GetHistoricalFaceValuesAsync(
        IReadOnlyList<BondFaceValueRequest> requests,
        CancellationToken cancellationToken)
        => bondsProvider.GetHistoricalFaceValuesAsync(requests, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetTradingCurrenciesAsync(CancellationToken cancellationToken)
        => bondsProvider.GetTradingCurrenciesAsync(cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> GetFaceUnitsAsync(CancellationToken cancellationToken)
        => bondsProvider.GetFaceUnitsAsync(cancellationToken);
}
