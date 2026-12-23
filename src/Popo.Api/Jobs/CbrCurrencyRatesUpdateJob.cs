using Popo.MarketData.Bonds;
using Popo.MarketData.Contracts;
using Popo.MarketData;
using Popo.Core.Common;
using Popo.MarketData.HttpClients;
using Popo.Api.Jobs.Initialization;

namespace Popo.Api.Jobs.Jobs;

public sealed class CbrCurrencyRatesUpdateJob(
    ICbrHttpClient cbrHttpClient,
    IBondsProvider bondsProvider,
    ICurrencyRatesStore store,
    ILogger<CbrCurrencyRatesUpdateJob> logger,
    IInitializationProgressReporter progressReporter)
    : JobBase(logger, progressReporter), ICbrCurrencyRatesUpdateJob
{
    private static readonly DateOnly HistoryStart = new(2025, 1, 1);

    public async Task UpdateAsync(CancellationToken ct = default)
    {
        var settlementCurrencies = await bondsProvider.GetTradingCurrenciesAsync(ct);
        var faceCurrencies = await bondsProvider.GetFaceUnitsAsync(ct);
        var currencies = settlementCurrencies
            .Concat(faceCurrencies)
            .Select(NormalizeCurrencyCode)
            .Where(x => x != "RUB")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        await ReportProgressAsync(0, currencies.Count, "Загрузка курсов валют ЦБ", ct);

        if (currencies.Count == 0)
        {
            logger.LogInformation("Обновление курсов ЦБ пропущено: валютные облигации не найдены.");
            return;
        }

        var definitions = await ExecuteWithRetryAsync(
            () => cbrHttpClient.GetCurrenciesAsync(ct),
            "получение списка валют ЦБ",
            ct);
        var definitionsByCode = definitions.ToDictionary(x => x.CurrencyCode, StringComparer.OrdinalIgnoreCase);
        var to = MoscowTime.Today;
        var entities = new List<CbrCurrencyRateDto>();

        foreach (var currencyCode in currencies)
        {
            if (!definitionsByCode.TryGetValue(currencyCode, out var definition))
            {
                logger.LogWarning("В списке валют ЦБ не найдена валюта {CurrencyCode}.", currencyCode);
                continue;
            }

            var rates = await ExecuteWithRetryAsync(
                () => cbrHttpClient.GetCurrencyRatesAsync(definition, HistoryStart, to, ct),
                $"получение курсов ЦБ {currencyCode}",
                ct);
            entities.AddRange(rates);
            await ReportProgressAsync(currencies.IndexOf(currencyCode) + 1, currencies.Count,
                "Загрузка курсов валют ЦБ", ct);
        }

        if (entities.Count == 0)
        {
            logger.LogInformation("Обновление курсов ЦБ завершено: источник не вернул курсы.");
            return;
        }

        await store.UpsertAsync(entities, ct);

        logger.LogInformation(
            "Обновление курсов ЦБ завершено: загружено курсов — {RateCount}, валют — {CurrencyCount}.",
            entities.Count,
            currencies.Count);
    }

    private static string NormalizeCurrencyCode(string currencyCode) =>
        currencyCode.Trim().ToUpperInvariant() switch
        {
            "SUR" or "RUR" => "RUB",
            var normalized => normalized
        };
}

public interface ICbrCurrencyRatesUpdateJob : IHangfireJob
{
}
