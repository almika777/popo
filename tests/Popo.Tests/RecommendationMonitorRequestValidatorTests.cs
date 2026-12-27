using Popo.Core.Enums;
using Popo.MarketData;
using Popo.Recommendations.Models;
using FluentValidation;
using NUnit.Framework;
using Popo.Api.Models;
using Popo.Api.Validators;
using Popo.Recommendations;

namespace Popo.Tests;

[TestFixture]
public sealed class RecommendationMonitorRequestValidatorTests
{
    [Test]
    public async Task Validator_AcceptsInclusiveRatingAndYtmRanges()
    {
        var result = await new RecommendationMonitorRequestValidator().ValidateAsync(Request(
            "Рейтинг AA–AA+ и доходность 17–25%",
            CreditRating.AA,
            CreditRating.AA_plus,
            17d,
            25d));

        Assert.That(result.IsValid, Is.True);
    }

    [Test]
    public async Task Validator_RejectsEmptyNamesAndInvertedRanges()
    {
        var result = await new RecommendationMonitorRequestValidator().ValidateAsync(Request(
            " ",
            CreditRating.AA_plus,
            CreditRating.AA,
            25d,
            17d));

        var propertyNames = result.Errors.Select(x => x.PropertyName);
        Assert.That(propertyNames, Does.Contain(nameof(RecommendationMonitorRequest.Name)));
        Assert.That(propertyNames, Does.Contain("Settings.MaximumRating"));
        Assert.That(propertyNames, Does.Contain("Settings.MaximumYtm"));
    }

    [Test]
    public async Task Validator_RejectsMissingSettingsAndNegativeMaximumMaturity()
    {
        var validator = new RecommendationMonitorRequestValidator();
        var missingSettings = await validator.ValidateAsync(new RecommendationMonitorRequest("Тест", null!));
        var negativeMaximum = await validator.ValidateAsync(Request(
            "Тест", CreditRating.AA, null, 17d, 25d) with
        {
            Settings = new RecommendationMonitorSettingsRequest(
                CreditRating.AA, null, null, -1, 1_000d, 90, 25d, 17d)
        });

        Assert.That(missingSettings.IsValid, Is.False);
        Assert.That(negativeMaximum.Errors.Select(x => x.PropertyName), Does.Contain("Settings.MaximumMaturityDays"));
    }

    private static RecommendationMonitorRequest Request(
        string name,
        CreditRating minimumRating,
        CreditRating? maximumRating,
        double minimumYtm,
        double maximumYtm) => new(
        name,
        new RecommendationMonitorSettingsRequest(
            minimumRating,
            maximumRating,
            30,
            730,
            1_000d,
            90,
            maximumYtm,
            minimumYtm));
}
