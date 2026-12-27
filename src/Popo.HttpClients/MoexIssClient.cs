using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Popo.HttpClients.Contracts.Iss;

namespace Popo.HttpClients;

public sealed class MoexIssClient
{
    private readonly MoexBondClient _bonds;
    private readonly MoexFundClient _funds;

    public MoexIssClient(IHttpClientFactory client, IMemoryCache cache, ILogger<MoexIssClient>? logger = null)
    {
        var transport = new MoexIssTransport(client, cache, logger);
        _bonds = new MoexBondClient(transport, logger);
        _funds = new MoexFundClient(transport);
    }

    public Task<Dictionary<string, List<MoexBond>>> GetActiveBondsSecuritiesAsync(CancellationToken ct)
        => _bonds.GetActiveBondsSecuritiesAsync(ct);

    public Task<Dictionary<string, List<MoexMarketdata>>> GetBondsMarketdataCachedAsync(CancellationToken ct)
        => _bonds.GetBondsMarketdataCachedAsync(ct);

    public Task<Dictionary<string, List<MoexMarketdata>>> GetBondsMarketdataAsync(CancellationToken ct)
        => _bonds.GetBondsMarketdataAsync(ct);

    /// <summary>Запрашивает котировку фонда для заданных SECID и режима торгов и кэширует ответ на один час.</summary>
    /// <param name="secId">Код фонда на MOEX.</param>
    /// <param name="boardId">Режим торгов фонда.</param>
    /// <param name="ct">Токен отмены HTTP-запроса.</param>
    /// <returns>Строка рыночных данных фонда.</returns>
    public Task<MoexMarketdata> GetMoneyMarketFundMarketdataAsync(string secId, string boardId, CancellationToken ct)
        => _funds.GetMoneyMarketFundMarketdataAsync(secId, boardId, ct);

    public Task<List<MoexIndexHistory>> GetLqdtIndexHistoryAsync(CancellationToken ct)
        => _funds.GetLqdtIndexHistoryAsync(ct);

    public Task<List<MoexIndexHistory>> GetLqdtPriceHistoryAsync(CancellationToken ct)
        => _funds.GetLqdtPriceHistoryAsync(ct);

    public Task<List<MoexIndexHistory>> GetMoneyMarketFundPriceHistoryAsync(string secId, CancellationToken ct)
        => _funds.GetMoneyMarketFundPriceHistoryAsync(secId, ct);

    public Task<MoexBondization> GetFutureAmortsAndCoupons(string secId, CancellationToken ct)
        => _bonds.GetFutureAmortsAndCoupons(secId, ct);

    public Task<List<MoexHistoryYields>> GetBondHistoryPageAsync(string secId, string boardId,
        DateOnly? from = null, CancellationToken ct = default)
        => _bonds.GetBondHistoryPageAsync(secId, boardId, from, ct);

    public Task<MoexBondDescription> GetSecurityDescriptionAsync(string secId, CancellationToken ct)
        => _bonds.GetSecurityDescriptionAsync(secId, ct);

    public Task<List<MoexEmitentDescription>> GetAllEmitentDescriptionAsync(CancellationToken ct)
        => _bonds.GetAllEmitentDescriptionAsync(ct);

    public Task<List<SecDescription>> GetActiveSecAsync(CancellationToken ct)
        => _bonds.GetActiveSecAsync(ct);
}
