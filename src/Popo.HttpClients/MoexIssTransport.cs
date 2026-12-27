using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Popo.HttpClients.Contracts.Iss;
using Popo.HttpClients.Serialization.Iss;

namespace Popo.HttpClients;

internal sealed class MoexIssTransport
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> CacheLocks = new();
    private readonly HttpClient _httpClient;
    private readonly IMemoryCache _cache;
    private readonly ILogger<MoexIssClient>? _logger;

    internal MoexIssTransport(IHttpClientFactory client, IMemoryCache cache, ILogger<MoexIssClient>? logger)
    {
        _httpClient = client.CreateClient("MoexHttpClient");
        _httpClient.BaseAddress = new Uri("https://iss.moex.com/iss/");
        _httpClient.DefaultRequestHeaders.Add("Accept", "application/json");
        _cache = cache;
        _logger = logger;
    }

    /// <summary>Возвращает значение из кеша или единожды загружает и кеширует его под блокировкой ключа.</summary>
    internal async Task<T> GetOrCreateWithLockAsync<T>(
        string cacheKey, 
        Func<Task<T>> factory, 
        CancellationToken ct,
        TimeSpan? cacheDuration = null) where T : class
    {
        if (_cache.TryGetValue<T>(cacheKey, out var existing) && existing is not null)
            return existing;

        var semaphore = CacheLocks.GetOrAdd(cacheKey, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(ct);
        try
        {
            if (_cache.TryGetValue<T>(cacheKey, out var recheck) && recheck is not null)
                return recheck;

            var created = await _cache.GetOrCreateAsync(cacheKey, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = cacheDuration ?? CacheDuration;
                return await factory();
            });
            return created ?? throw new InvalidOperationException($"Фабрика кеша вернула пустой результат для {cacheKey}.");
        }
        finally
        {
            semaphore.Release();
        }
    }

    /// <summary>Повторяет GET при обрыве TLS или незавершённом теле ответа в пределах общего таймаута.</summary>
    internal async Task<HttpResponseMessage> GetWithRetryAsync(string url, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        if (_httpClient.Timeout != Timeout.InfiniteTimeSpan)
            timeout.CancelAfter(_httpClient.Timeout);

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await _httpClient.GetAsync(url, timeout.Token).ConfigureAwait(false);
            }
            catch (HttpRequestException exception) when (
                attempt < 2 && !timeout.IsCancellationRequested && IsTransientReadFailure(exception))
            {
                _logger?.LogWarning("Повтор запроса MOEX {Path}, попытка {Attempt}, ошибка {Error}.",
                    url.Split('?')[0], attempt + 2, exception.InnerException is HttpIOException io
                        ? io.HttpRequestError : exception.HttpRequestError);
                var delay = TimeSpan.FromMilliseconds(250 * (attempt + 1) + Random.Shared.Next(100));
                await Task.Delay(delay, timeout.Token).ConfigureAwait(false);
            }
        }
    }

    internal static bool IsTransientReadFailure(HttpRequestException exception) =>
        exception.HttpRequestError == HttpRequestError.ResponseEnded
        || exception.InnerException is HttpIOException { HttpRequestError: HttpRequestError.ResponseEnded }
        || exception.HttpRequestError == HttpRequestError.SecureConnectionError && exception.InnerException is IOException;

    /// <summary>Выполняет GET-запрос к MOEX ISS и разбирает указанный блок строк ответа.</summary>
    internal async Task<List<T>> GetCollectionAsync<T>(
        string url,
        string rootElement,
        CancellationToken ct) where T : class, new()
    {
        using var response = await GetWithRetryAsync(url, ct).ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        var json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return ParseMoexResult<T>(json, rootElement);
    }

    /// <summary>Преобразует табличный блок MOEX ISS из JSON в типизированные объекты.</summary>
    internal List<T> ParseMoexResult<T>(string json, string rootElement) where T : class, new()
    {
        using var jsonDocument = JsonDocument.Parse(json);
        if (!jsonDocument.RootElement.TryGetProperty(rootElement, out var securitiesBlock))
            return [];

        var options = new JsonSerializerOptions()
        {
            PropertyNameCaseInsensitive = true
        };
        options.Converters.Add(new DateOnlyConvertor());

        var moexResponse = JsonSerializer.Deserialize<MoexResponse<T>>(securitiesBlock.GetRawText(), options);
        return moexResponse is { Data: not null }
            ? moexResponse.GetTypedData(options).ToList()
            : [];
    }
}
