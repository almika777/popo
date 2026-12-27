using Popo.HttpClients.Contracts.Iss;

namespace Popo.HttpClients;

internal sealed class MoexFundClient(MoexIssTransport transport)
{
    private readonly MoexIssTransport _transport = transport;
    private static readonly TimeSpan MoneyMarketFundCacheDuration = TimeSpan.FromHours(1);
    private static readonly DateOnly LqdtIndexFirstCalculationDate = new(2022, 7, 22);
    private static readonly DateOnly LqdtFirstTradingDate = new(2022, 7, 22);
    private static readonly DateOnly TmonFirstTradingDate = new(2023, 7, 12);

    /// <summary>Запрашивает котировку фонда для заданных SECID и режима торгов и кэширует ответ на один час.</summary>
    /// <param name="secId">Код фонда на MOEX.</param>
    /// <param name="boardId">Режим торгов фонда.</param>
    /// <param name="ct">Токен отмены HTTP-запроса.</param>
    /// <returns>Строка рыночных данных фонда.</returns>
    public Task<MoexMarketdata> GetMoneyMarketFundMarketdataAsync(
        string secId,
        string boardId,
        CancellationToken ct)
    {
        var cacheKey = $"money-market-fund-marketdata:{secId}:{boardId}";
        return _transport.GetOrCreateWithLockAsync(cacheKey, async () =>
        {
            var encodedSecId = Uri.EscapeDataString(secId);
            var encodedBoardId = Uri.EscapeDataString(boardId);
            const string columns =
                "SECID,BOARDID,LAST,LCURRENTPRICE,MARKETPRICE2,MARKETPRICE,LCLOSEPRICE,CLOSEPRICE,SYSTIME";
            var url = $"engines/stock/markets/shares/boards/{encodedBoardId}/securities/{encodedSecId}.json" +
                      $"?iss.meta=off&iss.only=marketdata&marketdata.columns={columns}";
            var quote = (await _transport.GetCollectionAsync<MoexMarketdata>(url, "marketdata", ct)).FirstOrDefault();
            return quote ?? new MoexMarketdata { SecId = secId, BoardId = boardId };
        }, ct, MoneyMarketFundCacheDuration);
    }

    public async Task<List<MoexIndexHistory>> GetLqdtIndexHistoryAsync(CancellationToken ct)
    {
        const int pageSize = 100;
        var start = 0;
        var result = new List<MoexIndexHistory>();

        while (true)
        {
            var url =
                "history/engines/stock/markets/index/securities/LQDTM.json" +
                $"?iss.meta=off&iss.only=history,history.cursor&from={LqdtIndexFirstCalculationDate:yyyy-MM-dd}" +
                $"&history.columns=TRADEDATE,SECID,CLOSE&start={start}&limit={pageSize}";

            using var response = await _transport.GetWithRetryAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var history = _transport.ParseMoexResult<MoexIndexHistory>(json, "history");
            var cursor = _transport.ParseMoexResult<MoexHistoryCursor>(json, "history.cursor").FirstOrDefault();

            if (history.Count == 0)
                break;

            result.AddRange(history);

            var nextStart = GetNextHistoryStart(
                start,
                history.Count,
                pageSize,
                cursor,
                "MOEX вернул некорректный курсор истории LQDTM.");
            if (nextStart is null)
                break;

            start = nextStart.Value;
        }

        result.AddRange(await GetMoneyMarketFundPriceHistoryAsync("LQDT", ct));
        return result
            .OrderBy(value => value.SecId)
            .ThenBy(value => value.TradeDate)
            .ToList();
    }

    public Task<List<MoexIndexHistory>> GetLqdtPriceHistoryAsync(CancellationToken ct) =>
        GetMoneyMarketFundPriceHistoryAsync("LQDT", ct);

    public Task<List<MoexIndexHistory>> GetMoneyMarketFundPriceHistoryAsync(string secId, CancellationToken ct)
    {
        var firstTradingDate = secId switch
        {
            "LQDT" => LqdtFirstTradingDate,
            "TMON" => TmonFirstTradingDate,
            _ => throw new ArgumentException("Поддерживаются только фонды LQDT и TMON.", nameof(secId))
        };

        return GetMoneyMarketFundDailyPriceHistoryAsync(secId, firstTradingDate, ct);
    }

    private async Task<List<MoexIndexHistory>> GetMoneyMarketFundDailyPriceHistoryAsync(
        string secId,
        DateOnly firstTradingDate,
        CancellationToken ct)
    {
        const int pageSize = 100;
        var start = 0;
        int? totalRows = null;
        var result = new List<MoexIndexHistory>();
        var seenDates = new HashSet<DateOnly>();

        while (true)
        {
            var url =
                $"history/engines/stock/markets/shares/securities/{secId}.json" +
                $"?iss.meta=off&iss.only=history,history.cursor&from={firstTradingDate:yyyy-MM-dd}" +
                "&history.columns=TRADEDATE,SECID,BOARDID,LEGALCLOSEPRICE" +
                $"&start={start}&limit={pageSize}";

            using var response = await _transport.GetWithRetryAsync(url, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            var history = _transport.ParseMoexResult<MoexShareDailyHistory>(json, "history");
            var cursor = _transport.ParseMoexResult<MoexHistoryCursor>(json, "history.cursor").FirstOrDefault();
            if (cursor is null)
            {
                throw new InvalidOperationException($"MOEX вернул некорректный курсор истории дневных цен {secId}.");
            }

            if (totalRows.HasValue && cursor.Total != totalRows.Value)
            {
                throw new InvalidOperationException($"MOEX изменил общий размер истории дневных цен {secId} во время загрузки.");
            }

            totalRows ??= cursor.Total;
            foreach (var point in history)
            {
                if (point.TradeDate is null || point.SecId != secId ||
                    string.IsNullOrWhiteSpace(point.BoardId) || point.LegalClosePrice is null or <= 0)
                {
                    throw new InvalidOperationException($"MOEX вернул некорректную дневную цену {secId}.");
                }

                if (!seenDates.Add(point.TradeDate.Value))
                {
                    throw new InvalidOperationException($"MOEX вернул несколько цен {secId} за одну дату.");
                }

                result.Add(new MoexIndexHistory
                {
                    SecId = point.SecId,
                    TradeDate = point.TradeDate,
                    Close = point.LegalClosePrice
                });
            }

            var nextStart = GetNextMoneyMarketFundPriceHistoryStart(
                start,
                history.Count,
                pageSize,
                cursor,
                secId);
            if (nextStart is null)
                break;

            start = nextStart.Value;
        }

        return result.OrderBy(value => value.TradeDate).ToList();
    }

    private static int? GetNextMoneyMarketFundPriceHistoryStart(
        int start,
        int pageCount,
        int requestedPageSize,
        MoexHistoryCursor? cursor,
        string secId)
    {
        if (cursor is null)
        {
            throw new InvalidOperationException($"MOEX вернул некорректный курсор истории дневных цен {secId}.");
        }

        if (cursor.Index != start || cursor.Total < 0 || cursor.PageSize < 0 ||
            cursor.PageSize > requestedPageSize)
        {
            throw new InvalidOperationException($"MOEX вернул некорректный курсор истории дневных цен {secId}.");
        }

        if (pageCount == 0)
        {
            if (cursor.Index == cursor.Total && cursor.PageSize == 0)
                return null;

            if (cursor.Index == cursor.Total)
            {
                throw new InvalidOperationException($"MOEX вернул некорректный курсор истории дневных цен {secId}.");
            }

            throw new InvalidOperationException($"MOEX вернул неполную страницу истории дневных цен {secId}.");
        }

        if (cursor.Index >= cursor.Total || cursor.PageSize == 0)
        {
            throw new InvalidOperationException($"MOEX вернул некорректный курсор истории дневных цен {secId}.");
        }

        var expectedPageCount = Math.Min(cursor.PageSize, cursor.Total - cursor.Index);
        if (pageCount != expectedPageCount)
        {
            throw new InvalidOperationException($"MOEX вернул неполную страницу истории дневных цен {secId}.");
        }

        var nextStart = cursor.Index + cursor.PageSize;
        return nextStart >= cursor.Total ? null : nextStart;
    }

    private static int? GetNextHistoryStart(
        int start,
        int pageCount,
        int requestedPageSize,
        MoexHistoryCursor? cursor,
        string invalidCursorMessage)
    {
        if (pageCount == 0)
            return null;

        if (cursor is null)
            return pageCount < requestedPageSize ? null : start + pageCount;

        var actualPageSize = cursor.PageSize > 0 ? cursor.PageSize : pageCount;
        var nextStart = cursor.Index + actualPageSize;
        if (nextStart >= cursor.Total)
            return null;
        if (nextStart <= start)
            throw new InvalidOperationException(invalidCursorMessage);

        return nextStart;
    }
}
