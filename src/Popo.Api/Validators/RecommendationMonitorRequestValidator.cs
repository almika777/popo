using Popo.Recommendations.Models;
using FluentValidation;
using Popo.Api.Models;

namespace Popo.Api.Validators;

public sealed class RecommendationMonitorRequestValidator : AbstractValidator<RecommendationMonitorRequest>
{
    public RecommendationMonitorRequestValidator()
    {
        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithMessage("Укажите название монитора.")
            .MaximumLength(120)
            .WithMessage("Название монитора не должно быть длиннее 120 символов.");
        RuleFor(x => x.Settings)
            .NotNull()
            .WithMessage("Укажите настройки монитора.")
            .DependentRules(() =>
            {
                RuleFor(x => x.Settings.MinimumRating).IsInEnum();
                RuleFor(x => x.Settings.MaximumRating)
                    .Must((request, maximum) => maximum is null ||
                        (Enum.IsDefined(maximum.Value) && maximum.Value >= request.Settings.MinimumRating))
                    .WithMessage("Максимальный рейтинг должен быть известным и не ниже минимального.");
                RuleFor(x => x.Settings.InstrumentType).IsInEnum();
                RuleFor(x => x.Settings.MaximumYtm)
                    .Must((request, maximum) => double.IsFinite(maximum) && maximum >= request.Settings.MinimumYtm)
                    .WithMessage("Максимальная доходность должна быть конечной и не ниже минимальной.");
                RuleFor(x => x.Settings.MinimumYtm)
                    .Must(double.IsFinite)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Минимальная доходность должна быть неотрицательным числом.");
                RuleFor(x => x.Settings.MinimumMedianDailyVolume)
                    .Must(double.IsFinite)
                    .GreaterThanOrEqualTo(0)
                    .WithMessage("Минимальная ликвидность должна быть неотрицательным числом.");
                RuleFor(x => x.Settings.OfferWindowDays).GreaterThanOrEqualTo(0);
                RuleFor(x => x.Settings.MinimumMaturityDays)
                    .GreaterThanOrEqualTo(0)
                    .When(x => x.Settings.MinimumMaturityDays.HasValue);
                RuleFor(x => x.Settings.MaximumMaturityDays)
                    .GreaterThanOrEqualTo(0)
                    .When(x => x.Settings.MaximumMaturityDays.HasValue);
                RuleFor(x => x.Settings.MaximumMaturityDays)
                    .GreaterThanOrEqualTo(x => x.Settings.MinimumMaturityDays)
                    .When(x => x.Settings.MinimumMaturityDays.HasValue && x.Settings.MaximumMaturityDays.HasValue)
                    .WithMessage("Максимальный срок должен быть не меньше минимального.");
            });
    }
}

public sealed class RecommendationMonitorExclusionsRequestValidator : AbstractValidator<RecommendationMonitorExclusionsRequest>
{
    public RecommendationMonitorExclusionsRequestValidator()
    {
        RuleFor(x => x.IssuerIds).NotNull();
        RuleForEach(x => x.IssuerIds).GreaterThan(0);
        RuleFor(x => x.SecurityIds).NotNull();
        RuleForEach(x => x.SecurityIds)
            .Must(value => !string.IsNullOrWhiteSpace(value) && value.Length <= 40)
            .WithMessage("Укажите корректный код бумаги длиной до 40 символов.");
    }
}
