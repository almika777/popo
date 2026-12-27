using Popo.MarketData;
using Popo.Core.Enums;
using NUnit.Framework;
using Popo.Recommendations;

namespace Popo.Tests;

[TestFixture]
public sealed class RecommendationMonitorFilterTests
{
    [Test]
    public void Filter_UsesCandidateYieldDisplayedInSnapshot()
    {
        var assessments = new[]
        {
            Assessment("IN_RANGE", 22d, CreditRating.AA) with { Ytm = 10d },
            Assessment("OUT_OF_RANGE", 10d, CreditRating.AA) with { Ytm = 22d }
        };

        var candidates = RecommendationMonitorFilter.Filter(
            assessments, Settings(minimumYtm: 20d, maximumYtm: 25d), null, [], []);

        Assert.That(candidates.Select(x => x.SecId), Is.EqualTo(new[] { "IN_RANGE" }));
    }

    [Test]
    public void Filter_IncludesBothRatingAndYtmBoundaries()
    {
        var assessments = new[]
        {
            Assessment("LOW", 20d, CreditRating.BBB),
            Assessment("MIN", 20d, CreditRating.AA),
            Assessment("MAX", 25d, CreditRating.AA_plus),
            Assessment("HIGH", 20d, CreditRating.AAA),
            Assessment("YTM_LOW", 19.99d, CreditRating.AA),
            Assessment("YTM_HIGH", 25.01d, CreditRating.AA)
        };

        var candidates = RecommendationMonitorFilter.Filter(
            assessments,
            Settings(minimumYtm: 20d, maximumYtm: 25d),
            CreditRating.AA_plus,
            [],
            []);

        Assert.That(candidates.Select(x => x.SecId), Is.EquivalentTo(new[] { "MIN", "MAX" }));
    }

    [Test]
    public void Filter_AppliesIssuerAndSecurityExclusionsToEverySettingsSet()
    {
        var assessments = new[]
        {
            Assessment("ALLOWED", 22d, CreditRating.AA, issuerId: 1),
            Assessment("ISSUER_EXCLUDED", 22d, CreditRating.AA, issuerId: 2),
            Assessment("SECURITY_EXCLUDED", 22d, CreditRating.AA, issuerId: 3)
        };

        var candidates = RecommendationMonitorFilter.Filter(
            assessments,
            Settings(minimumYtm: 20d, maximumYtm: 25d),
            CreditRating.AA_plus,
            [2],
            ["SECURITY_EXCLUDED"]);

        Assert.That(candidates.Select(x => x.SecId), Is.EqualTo(new[] { "ALLOWED" }));
    }

    private static InvestmentStrategySettings Settings(double minimumYtm, double maximumYtm) => new(
        CreditRating.AA,
        null,
        null,
        0d,
        0,
        maximumYtm,
        minimumYtm);

    private static BondAssessment Assessment(
        string secId,
        double ytm,
        CreditRating rating,
        int issuerId = 1)
    {
        var candidate = new BondCandidate(
            secId,
            "TQCB",
            issuerId,
            $"Issuer {issuerId}",
            "RUB",
            ytm,
            100d,
            rating,
            new DateOnly(2030, 1, 1),
            null,
            BondCouponType.Fixed,
            10_000d,
            new DateOnly(2030, 1, 1),
            BondYieldDateType.Maturity,
            new BondYieldCalculationDetails(
                new DateOnly(2026, 12, 7),
                100d,
                1_000d,
                0d,
                1_000d,
                1_000d,
                []));

        return new BondAssessment(
            secId,
            "TQCB",
            secId,
            "RUB",
            "RUB",
            candidate.YieldDate,
            ytm,
            rating,
            10_000d,
            10_000d,
            true,
            true,
            true,
            candidate,
            []);
    }
}
