using Popo.MarketData.Contracts.Iss;

namespace Popo.Portfolio.Returns;

internal sealed class LqdtBenchmarkSeriesCalculator
{
    private readonly MoneyMarketFundBenchmarkSeriesCalculator _calculator = new("LQDT");

    public LqdtBenchmarkSeriesCalculation Calculate(
        DateOnly from,
        DateOnly to,
        IReadOnlyCollection<MoexIndexHistory> history)
    {
        var result = _calculator.Calculate(from, to, history);
        return new LqdtBenchmarkSeriesCalculation(result.StartPriceDate, result.EndPriceDate, result.Series);
    }
}

internal sealed class MoneyMarketFundBenchmarkSeriesCalculator(string secId)
{

    public MoneyMarketFundBenchmarkSeriesCalculation Calculate(
        DateOnly from,
        DateOnly to,
        IReadOnlyCollection<MoexIndexHistory> history)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (to < from)
        {
            throw new ArgumentException("Конечная дата не может быть раньше начальной.", nameof(to));
        }

        var rows = history
            .Where(value => string.Equals(value.SecId, secId, StringComparison.Ordinal) && value.TradeDate.HasValue)
            .OrderBy(value => value.TradeDate)
            .ToArray();
        var periodRows = rows
            .Where(value => value.TradeDate!.Value >= from && value.TradeDate.Value <= to)
            .ToArray();
        if (periodRows.Length == 0)
        {
            throw new PortfolioBenchmarkHistoryUnavailableException(
                $"Нет торговых цен {secId} в периоде с {from:yyyy-MM-dd} по {to:yyyy-MM-dd}.");
        }

        var nextQuoteDate = rows
            .Where(value => value.TradeDate!.Value > to && value.Close is > 0)
            .Select(value => value.TradeDate)
            .FirstOrDefault();
        var nextQuoteRows = nextQuoteDate.HasValue
            ? rows.Where(value => value.TradeDate == nextQuoteDate && value.Close is > 0).ToArray()
            : [];
        var previousQuoteDate = rows
            .LastOrDefault(value => value.TradeDate!.Value < periodRows[0].TradeDate!.Value && value.Close is > 0)
            ?.TradeDate;
        var previousQuoteRows = previousQuoteDate.HasValue
            ? rows.Where(value => value.TradeDate == previousQuoteDate && value.Close is > 0).ToArray()
            : [];
        var relevantRows = previousQuoteRows.Concat(periodRows).Concat(nextQuoteRows);

        var duplicate = relevantRows
            .GroupBy(value => value.TradeDate)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidPortfolioBenchmarkHistoryException(
                $"В истории {secId} несколько цен за {duplicate.Key:yyyy-MM-dd}.");
        }

        var periodPrices = periodRows.Select(value => ToPrice(value, secId)).ToArray();
        var prices = relevantRows.Select(value => ToPrice(value, secId)).ToArray();
        var startObservationDate = periodPrices[0].Date;
        var endObservationDate = periodPrices[^1].Date;
        var startPrice = periodPrices[0].Value;

        var points = new List<PortfolioBenchmarkPoint>();
        var date = startObservationDate;
        while (true)
        {
            var price = GetPriceAtDate(date, prices);
            points.Add(CreatePoint(date, price / startPrice - 1d));
            if (date == to)
            {
                break;
            }

            date = date.AddDays(1);
        }

        var returnPercent = points[^1].ProfitPercent!.Value;
        if (!double.IsFinite(returnPercent) || returnPercent < -1d)
        {
            throw new InvalidPortfolioBenchmarkHistoryException(
                $"Невозможно рассчитать доходность {secId} по историческим ценам.");
        }

        return new MoneyMarketFundBenchmarkSeriesCalculation(
            startObservationDate,
            endObservationDate,
            new BenchmarkSeriesCalculation(returnPercent, points));
    }

    private static double GetPriceAtDate(
        DateOnly date,
        IReadOnlyList<PriceValue> prices)
    {
        var nextIndex = -1;
        for (var index = 0; index < prices.Count; index++)
        {
            if (prices[index].Date >= date)
            {
                nextIndex = index;
                break;
            }
        }

        if (nextIndex >= 0)
        {
            var next = prices[nextIndex];
            if (next.Date == date || nextIndex == 0)
            {
                return next.Value;
            }

            return InterpolatePrice(prices[nextIndex - 1], next, date);
        }

        var last = prices[^1];
        if (prices.Count < 2)
        {
            return last.Value;
        }

        var previous = prices[^2];
        var elapsedDays = date.DayNumber - last.Date.DayNumber;
        var observedDays = last.Date.DayNumber - previous.Date.DayNumber;
        var dailyFactor = Math.Pow(last.Value / previous.Value, 1d / observedDays);
        return last.Value * Math.Pow(dailyFactor, elapsedDays);
    }

    private static double InterpolatePrice(PriceValue previous, PriceValue next, DateOnly date)
    {
        // Spread each observed close-to-close return over all calendar days, including weekends.
        var elapsedDays = date.DayNumber - previous.Date.DayNumber;
        var observedDays = next.Date.DayNumber - previous.Date.DayNumber;
        var dailyFactor = Math.Pow(next.Value / previous.Value, 1d / observedDays);
        return previous.Value * Math.Pow(dailyFactor, elapsedDays);
    }

    private static PriceValue ToPrice(MoexIndexHistory value, string secId)
    {
        if (value.TradeDate is null || value.Close is null || value.Close <= 0)
        {
            throw new InvalidPortfolioBenchmarkHistoryException($"В истории MOEX найдено некорректное значение цены {secId}.");
        }

        return new PriceValue(value.TradeDate.Value, (double)value.Close.Value, true);
    }

    private static PortfolioBenchmarkPoint CreatePoint(DateOnly date, double returnPercent) =>
        new(date, returnPercent, returnPercent);
}
