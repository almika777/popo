using Popo.Core.Enums;

namespace Popo.MarketData;

public record struct RatingsDto(
    string Isin,
    CreditRating? Acra,
    CreditRating? Expert,
    CreditRating? Nra,
    CreditRating? Nkr);