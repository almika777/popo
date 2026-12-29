using Popo.MarketData;
using Popo.Core.Enums;
using Popo.Monitoring;
using Popo.Monitoring.Monitors;

namespace Popo.Monitoring.Models;

public sealed record RecommendationMonitorSettingsRequest(
    CreditRating MinimumRating,
    CreditRating? MaximumRating,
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
    public RecommendationMonitorSettings ToDomain() => new(
        MinimumRating,
        MinimumMaturityDays,
        MaximumMaturityDays,
        MinimumMedianDailyVolume,
        OfferWindowDays,
        MaximumYtm,
        MinimumYtm,
        InstrumentType,
        Normalize(FaceUnit),
        Normalize(CurrencyId));

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
}

public sealed record RecommendationMonitorRequest(
    string Name,
    RecommendationMonitorSettingsRequest Settings);

public sealed record RecommendationMonitorSettingsResponse(
    CreditRating MinimumRating,
    CreditRating? MaximumRating,
    int? MinimumMaturityDays,
    int? MaximumMaturityDays,
    double MinimumMedianDailyVolume,
    int OfferWindowDays,
    double MaximumYtm,
    double MinimumYtm,
    BondInstrumentType InstrumentType,
    string? FaceUnit,
    string? CurrencyId);

public sealed record RecommendationMonitorResponse(
    int Id,
    string Name,
    RecommendationMonitorSettingsResponse Settings,
    bool IsActive);

public sealed record RecommendationMonitorActiveRequest(bool IsActive);

public sealed record RecommendationMonitorRunResponse(
    long Id,
    int MonitorId,
    DateTimeOffset ScheduledSlot,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    RecommendationMonitorRunStatus Status,
    string? Error,
    int CandidateCount,
    bool IsManual);

public sealed record RecommendationMonitorRunDetailsResponse(
    RecommendationMonitorRunResponse Run,
    IReadOnlyList<RecommendationMonitorCandidateResponse> Candidates);

public sealed record RecommendationMonitorExclusionsRequest(int[] IssuerIds, string[] SecurityIds);
public sealed record RecommendationMonitorExclusionsResponse(int[] IssuerIds, string[] SecurityIds);

public static class RecommendationMonitorApiMapper
{
    public static RecommendationMonitor CreateDomain(
        RecommendationMonitorRequest request,
        int id = 0,
        bool isActive = true) => new(
        id,
        request.Name.Trim(),
        request.Settings.ToDomain(),
        request.Settings.MaximumRating,
        isActive);

    public static RecommendationMonitorResponse ToResponse(RecommendationMonitor monitor) => new(
        monitor.Id,
        monitor.Name,
        new RecommendationMonitorSettingsResponse(
            monitor.Settings.MinimumRating,
            monitor.MaximumRating,
            monitor.Settings.MinimumMaturityDays,
            monitor.Settings.MaximumMaturityDays,
            monitor.Settings.MinimumMedianDailyVolume,
            monitor.Settings.OfferWindowDays,
            monitor.Settings.MaximumYtm,
            monitor.Settings.MinimumYtm,
            monitor.Settings.InstrumentType,
            monitor.Settings.FaceUnit,
            monitor.Settings.CurrencyId),
        monitor.IsActive);

    public static RecommendationMonitorRunResponse ToResponse(RecommendationMonitorRun run) => new(
        run.Id,
        run.MonitorId,
        run.ScheduledSlot,
        run.StartedAt,
        run.CompletedAt,
        run.Status,
        run.Error,
        run.CandidateCount,
        run.IsManual);

    public static RecommendationMonitorRunDetailsResponse ToResponse(RecommendationMonitorRunDetails details) => new(
        ToResponse(details.Run),
        RecommendationMonitorCandidateApiMapper.ToResponse(details.Candidates));
}

public sealed record RecommendationMonitorIssuer(int Id, string Name);
public sealed record RecommendationMonitorReferenceDataResponse(
    IReadOnlyList<RecommendationMonitorIssuer> Issuers,
    IReadOnlyList<string> TradingCurrencies,
    IReadOnlyList<string> FaceUnits);
