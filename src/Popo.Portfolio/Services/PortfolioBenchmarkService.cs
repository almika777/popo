using Popo.MarketData;
using System.Net.Http;
using System.Text.Json;
using Popo.MarketData.Contracts.Iss;
using Popo.Core.Common;
using Popo.MarketData.HttpClients;
using Popo.Portfolio.Returns;

namespace Popo.Portfolio.Services;

public sealed class PortfolioBenchmarkService(
    IPortfolioValuationsProvider valuationsProvider,
    IPortfolioCashFlowsProvider cashFlowsProvider,
    IMoexIndexHistoryStore indexHistoryStore,
    IMoexHttpClient moexHttpClient,
    PortfolioBenchmarkCalculator calculator,
    IPortfolioBondBenchmarkHistoryProvider? bondHistoryProvider = null)
{
    private const string BenchmarkBondSecId = "RU000A10F504";
    private const string BenchmarkBondBoardId = "TQCB";

    public async Task<PortfolioBenchmarkResult> CalculateAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken,
        bool includeLqdt = true,
        bool includeIndexedBond = true,
        bool includeTmon = false)
    {
        var valuationsTask = valuationsProvider.GetValuationsAsync(cancellationToken);
        var cashFlowsTask = cashFlowsProvider.GetCashFlowsAsync(cancellationToken);

        await Task.WhenAll(valuationsTask, cashFlowsTask);
        MoexIndexHistory[] lqdtPriceHistory = [];
        string? lqdtUnavailableReason = null;
        MoexIndexHistory[] tmonPriceHistory = [];
        string? tmonUnavailableReason = null;
        if (includeLqdt)
        {
            try
            {
                lqdtPriceHistory = (await moexHttpClient.GetLqdtPriceHistoryAsync(cancellationToken))
                    .Where(value => string.Equals(value.SecId, "LQDT", StringComparison.Ordinal))
                    .ToArray();
                if (!lqdtPriceHistory.Any(value => value.TradeDate.HasValue && value.Close is > 0))
                {
                    lqdtUnavailableReason = "MOEX не вернул торговые цены LQDT. Повторите расчёт позже.";
                    lqdtPriceHistory = [];
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or
                                                   InvalidOperationException or JsonException or
                                                   OperationCanceledException)
            {
                lqdtUnavailableReason = "Не удалось загрузить историю LQDT с MOEX. Повторите расчёт позже.";
            }
        }
        if (includeTmon)
        {
            try
            {
                tmonPriceHistory = (await moexHttpClient.GetMoneyMarketFundPriceHistoryAsync("TMON", cancellationToken))
                    .Where(value => string.Equals(value.SecId, "TMON", StringComparison.Ordinal))
                    .ToArray();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception) when (exception is HttpRequestException or IOException or
                                                   InvalidOperationException or JsonException or
                                                   OperationCanceledException)
            {
                tmonUnavailableReason = "Не удалось загрузить историю TMON с MOEX. Повторите расчёт позже.";
            }
        }

        PortfolioBenchmarkResult result;
        try
        {
            PortfolioBondBenchmarkHistory? indexedBondHistory = null;
            if (includeIndexedBond && bondHistoryProvider is not null)
            {
                indexedBondHistory = await bondHistoryProvider.GetHistoryAsync(
                    BenchmarkBondSecId,
                    BenchmarkBondBoardId,
                    from,
                    to,
                    cancellationToken);
            }

            result = calculator.Calculate(
                from,
                to,
                valuationsTask.Result.Select(x => new PortfolioValuationInput(x.Date, x.TotalValue)).ToArray(),
                cashFlowsTask.Result.Select(x => new PortfolioCashFlowInput(x.Date, x.Type, x.Amount)).ToArray(),
                lqdtPriceHistory,
                indexedBondHistory,
                includeLqdt,
                includeIndexedBond,
                tmonPriceHistory,
                includeTmon);
        }
        catch (PortfolioBenchmarkHistoryUnavailableException exception)
        {
            throw new InvalidApplicationRequestException(exception.Message, exception);
        }
        catch (MissingPortfolioBenchmarkValuationsException exception)
        {
            throw new InvalidApplicationRequestException(
                $"Для сравнения добавьте оценку портфеля на конец дня после денежных операций: {string.Join(", ", exception.RequiredDates.Select(date => date.ToString("yyyy-MM-dd")))}.",
                exception);
        }
        catch (MissingPortfolioValuationsException exception)
        {
            throw new InvalidApplicationRequestException(
                $"Для сравнения добавьте оценку портфеля на даты: {string.Join(", ", exception.RequiredDates.Select(date => date.ToString("yyyy-MM-dd")))}.",
                exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidApplicationRequestException(exception.Message, exception);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidApplicationRequestException(exception.Message, exception);
        }

        var successfulHistory = lqdtPriceHistory.Concat(tmonPriceHistory).ToArray();
        if (successfulHistory.Length > 0)
        {
            await indexHistoryStore.UpsertAsync(successfulHistory, cancellationToken);
        }

        return result with
        {
            LqdtUnavailableReason = lqdtUnavailableReason ?? result.LqdtUnavailableReason,
            TmonUnavailableReason = tmonUnavailableReason ?? result.TmonUnavailableReason
        };
    }
}
