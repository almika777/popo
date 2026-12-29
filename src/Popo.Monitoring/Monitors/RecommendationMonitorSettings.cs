using Popo.MarketData;
using Popo.Core.Enums;
namespace Popo.Monitoring;

public sealed record RecommendationMonitorSettings(
    CreditRating MinimumRating,
    int? MinimumMaturityDays,
    int? MaximumMaturityDays,
    double MinimumMedianDailyVolume,
    int OfferWindowDays,
    double MaximumYtm = 30d,
    double MinimumYtm = 15d,
    BondInstrumentType InstrumentType = BondInstrumentType.Any,
    string? FaceUnit = null,
    string? CurrencyId = null)
{
    public static RecommendationMonitorSettings Defaults => new(
        CreditRating.AA_minus,
        30,
        730,
        1000d,
        90,
        30d,
        15d,
        BondInstrumentType.Any,
        null,
        null);
}
