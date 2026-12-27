using Popo.Core;

namespace Popo.MarketData;

public sealed record BondReference(
    string SecId, string ShortName, string FaceUnit, string BondType, string BondSubType,
    int? CouponFrequency, double? InitialFaceValue, DateOnly? MatDate);

public sealed record BondSecurityReference(
    string SecId, string BoardId, string ShortName, string FaceUnit,
    string? BondType, string? BondSubType, DateOnly? MatDate);

public sealed record BondCouponReference(
    string SecId, DateOnly StartDate, DateOnly CouponDate, DateOnly? RecordDate,
    double? Value, double? ValueInRub, string FaceUnit, double InitialFaceValue);

public sealed record BondAmortizationReference(
    string SecId, DateOnly AmortDate, double? Value, double? ValueInRub,
    double? ValuePercent, double InitialFaceValue, string FaceUnit);

public sealed record BondReferenceData(
    IReadOnlyList<BondReference> Bonds,
    IReadOnlyList<BondSecurityReference> Securities,
    IReadOnlyList<BondCouponReference> Coupons,
    IReadOnlyList<BondAmortizationReference> Amortizations);

public interface IBondReferenceDataProvider
{
    /// <summary>Читает справочники и все купоны, ограничивая амортизации датой снимка.</summary>
    Task<BondReferenceData> GetReferencesAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, IReadSnapshot snapshot,
        CancellationToken cancellationToken);

    /// <summary>Возвращает периоды, начавшиеся не позже даты расчёта.</summary>
    Task<IReadOnlyList<BondCouponReference>> GetCouponScheduleAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, CancellationToken cancellationToken);

    /// <summary>Возвращает амортизации выбранных выпусков до даты расчёта включительно.</summary>
    Task<IReadOnlyList<BondAmortizationReference>> GetAmortizationScheduleAsync(
        IReadOnlyCollection<string> secIds, DateOnly asOf, CancellationToken cancellationToken);
}
