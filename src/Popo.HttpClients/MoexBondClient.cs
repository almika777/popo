using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Popo.HttpClients.Contracts.Iss;
using Popo.HttpClients.Common;
using Popo.MarketData;

namespace Popo.HttpClients;

internal sealed class MoexBondClient(MoexIssTransport transport, ILogger<MoexIssClient>? logger)
{
    private readonly MoexIssTransport _transport = transport;
    private readonly ILogger<MoexIssClient>? _logger = logger;
    private const string BondMarketdataColumns =
        "SECID,BOARDID,YIELD,BID,LAST,LASTTOPREVPRICE,NUMTRADES,VALTODAY,LCURRENTPRICE," +
        "MARKETPRICE2,MARKETPRICE,LCLOSEPRICE,CLOSEPRICE,LASTCHANGE,LASTCHANGEPRCNT,DURATION,SYSTIME";

    public async Task<Dictionary<string, List<MoexBond>>> GetActiveBondsSecuritiesAsync(CancellationToken ct)
    {
        return await _transport.GetOrCreateWithLockAsync(nameof(GetActiveBondsSecuritiesAsync), async () =>
        {
            return await GetBoardDictionaryAsync<MoexBond>(
                TradingBoardCurrencies.ByBoardId.Keys,
                boardId =>
                    $"engines/stock/markets/bonds/boards/{boardId}/securities.json?iss.only=securities",
                "securities", ct, GetSecuritiesInBatchesAsync);
        }, ct);
    }

    public Task<Dictionary<string, List<MoexMarketdata>>> GetBondsMarketdataCachedAsync(CancellationToken ct) =>
        _transport.GetOrCreateWithLockAsync(
            nameof(GetBondsMarketdataCachedAsync),
            () => GetBondsMarketdata(ct),
            ct);

    public Task<Dictionary<string, List<MoexMarketdata>>> GetBondsMarketdataAsync(CancellationToken ct) =>
        GetBondsMarketdata(ct);

    private Task<Dictionary<string, List<MoexMarketdata>>> GetBondsMarketdata(CancellationToken ct)
    {
        return GetBoardDictionaryAsync<MoexMarketdata>(
            TradingBoardCurrencies.ByBoardId.Keys,
            boardId =>
                $"engines/stock/markets/bonds/boards/{boardId}/securities.json" +
                $"?iss.only=marketdata&iss.meta=off&marketdata.columns={BondMarketdataColumns}",
            "marketdata", ct);
    }

    public async Task<MoexBondization> GetFutureAmortsAndCoupons(string secId, CancellationToken ct)
    {
        const int pageSize = 100;
        var start = 0;
        var encodedSecId = Uri.EscapeDataString(secId);
        var coupons = new List<MoexBondization.MoexBondCoupons>();
        var amorts = new List<MoexBondization.MoexBondAmortizations>();

        while (true)
        {
            var url = $"statistics/engines/stock/markets/bonds/bondization/{encodedSecId}.json" +
                      $"?iss.meta=off&iss.only=coupons,coupons.cursor,amortizations,amortizations.cursor" +
                      $"&start={start}&limit={pageSize}";

            using var response = await _transport.GetWithRetryAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var couponPage = _transport.ParseMoexResult<MoexBondization.MoexBondCoupons>(json, "coupons");
            var amortizationPage = _transport.ParseMoexResult<MoexBondization.MoexBondAmortizations>(json, "amortizations");
            coupons.AddRange(couponPage);
            amorts.AddRange(amortizationPage);

            var couponCursor = _transport.ParseMoexResult<MoexHistoryCursor>(json, "coupons.cursor").FirstOrDefault();
            var amortizationCursor = _transport.ParseMoexResult<MoexHistoryCursor>(json, "amortizations.cursor")
                .FirstOrDefault();
            var total = Math.Max(couponCursor?.Total ?? 0, amortizationCursor?.Total ?? 0);
            if ((couponPage.Count == 0 && amortizationPage.Count == 0)
                || couponCursor is null && amortizationCursor is null
                || start + pageSize >= total)
                break;

            start += pageSize;
        }

        return new MoexBondization
        {
            Amortizations = amorts,
            Coupons = coupons
        };
    }

    public async Task<List<MoexHistoryYields>> GetBondHistoryPageAsync(
        string secId,
        string boardId,
        DateOnly? from = null,
        CancellationToken ct = default)
    {
        var start = 0;
        var encodedSecId = Uri.EscapeDataString(secId);
        var encodedBoardId = Uri.EscapeDataString(boardId);

        var res = new List<MoexHistoryYields>();

        while (true)
        {
            var url =
                $"history/engines/stock/markets/bonds/boards/{encodedBoardId}/securities/{encodedSecId}.json" +
                $"?iss.meta=off&iss.only=history,history.cursor&start={start}&limit=100" +
                (from.HasValue ? $"&from={from.Value:yyyy-MM-dd}" : "");

            using var response = await _transport.GetWithRetryAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var history = _transport.ParseMoexResult<MoexHistoryYields>(json, "history");
            var cursor = _transport.ParseMoexResult<MoexHistoryCursor>(json, "history.cursor").FirstOrDefault();

            if (history.Count == 0 || cursor is null || start >= cursor.Total)
                break;

            start += 100;
            res.AddRange(history);
        }

        return res;
    }

    public async Task<MoexBondDescription> GetSecurityDescriptionAsync(string secId, CancellationToken ct)
    {
        var encodedSecId = Uri.EscapeDataString(secId);
        var url = $"securities/{encodedSecId}.json";

        var properties = await _transport.GetCollectionAsync<MoexSingleRow>(url, "description", ct);
        return MoexMapper.Map<MoexBondDescription>(properties.ToDictionary(x => x.Name, x => x.Value));
    }

    public async Task<List<MoexEmitentDescription>> GetAllEmitentDescriptionAsync(CancellationToken ct)
    {
        var start = 0;
        var result = new List<MoexEmitentDescription>();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var url =
                $"securities.json?group_by=group&group_by_filter=stock_bonds&iss.meta=off&iss.only=securities&start={start}";

            var descriptions = await _transport.GetCollectionAsync<MoexEmitentDescription>(url, "securities", ct);

            if (descriptions.Count == 0 || descriptions.All(x => x.IsTraded != 1))
                break;

            result.AddRange(descriptions.Where(x => x.IsTraded == 1));
            start += 100;
        }

        return result.DistinctBy(x => x.Id).ToList();
    }

    public async Task<List<SecDescription>> GetActiveSecAsync(CancellationToken ct)
    {
        var start = 0;
        var result = new List<SecDescription>();
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var url =
                $"securities.json?group_by=group&group_by_filter=stock_bonds&iss.meta=off&iss.only=securities&start={start}";

            var descriptions = await _transport.GetCollectionAsync<SecDescription>(url, "securities", ct);

            if (descriptions.Count == 0 || descriptions.All(x => x.IsTraded != 1))
                break;

            result.AddRange(descriptions.Where(x => x.IsTraded == 1));
            start += 100;
        }

        return result;
    }

    private async Task<Dictionary<string, List<T>>> GetBoardDictionaryAsync<T>(
        IEnumerable<string> boardIds,
        Func<string, string> urlFactory,
        string rootElement,
        CancellationToken ct,
        Func<string, CancellationToken, Task<List<T>>>? fallback = null) where T : class, new()
    {
        var result = new ConcurrentDictionary<string, List<T>>();

        await Parallel.ForEachAsync(boardIds, ct, async (boardId, innerCt) =>
        {
            List<T> payload;
            try
            {
                payload = await _transport.GetCollectionAsync<T>(urlFactory(boardId), rootElement, innerCt);
            }
            catch (HttpRequestException exception) when (fallback is not null &&
                !innerCt.IsCancellationRequested && MoexIssTransport.IsTransientReadFailure(exception))
            {
                _logger?.LogWarning("Неполный ответ MOEX для {BoardId}, загружаем бумаги группами.", boardId);
                payload = await fallback(boardId, innerCt);
            }
            if (payload.Count == 0)
                return;

            result.TryAdd(boardId, payload);
        });

        return result.ToDictionary();
    }

    /// <summary>Загружает большой справочник группами и проверяет полноту каждой группы.</summary>
    private async Task<List<MoexBond>> GetSecuritiesInBatchesAsync(string boardId, CancellationToken ct)
    {
        var path = $"engines/stock/markets/bonds/boards/{boardId}/securities.json";
        var index = await _transport.GetCollectionAsync<MoexBond>(
            $"{path}?iss.only=securities&iss.meta=off&securities.columns=SECID", "securities", ct);
        var ids = index.Select(item => item.SecId).ToArray();
        if (ids.Length == 0 || ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct(StringComparer.Ordinal).Count() != ids.Length)
            throw new InvalidOperationException($"MOEX вернул неполный или некорректный список бумаг для {boardId}.");

        var batches = ids.Chunk(50).ToArray();
        var results = new List<MoexBond>[batches.Length];
        await Parallel.ForEachAsync(Enumerable.Range(0, batches.Length),
            new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = 4 }, async (number, innerCt) =>
            {
                var batch = batches[number];
                var filter = string.Join(",", batch.Select(Uri.EscapeDataString));
                var rows = await _transport.GetCollectionAsync<MoexBond>(
                    $"{path}?iss.only=securities&iss.meta=off&securities={filter}", "securities", innerCt);
                var returned = rows.Select(row => row.SecId).ToArray();
                if (returned.Length != batch.Length ||
                    !new HashSet<string>(returned, StringComparer.Ordinal).SetEquals(batch))
                    throw new InvalidOperationException($"MOEX вернул неполную группу бумаг для {boardId}.");
                results[number] = rows;
            });
        return results.SelectMany(rows => rows).ToList();
    }
}
