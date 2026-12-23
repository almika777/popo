using Mapster;

namespace Popo.MarketData;

internal static class MarketDataMapping
{
    public static void Register()
    {
        TypeAdapterConfig<DateTimeOffset?, DateOnly?>.NewConfig()
            .MapWith(src => src.HasValue ? DateOnly.FromDateTime(src.Value.Date) : null);

        TypeAdapterConfig<DateTime?, DateOnly?>.NewConfig()
            .MapWith(src => src.HasValue ? DateOnly.FromDateTime(src.Value.Date) : null);
    }
}
