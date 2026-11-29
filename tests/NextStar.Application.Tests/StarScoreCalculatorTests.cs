using NextStar.Application.Scoring;
using NextStar.Application.Validation;
using NextStar.Domain;
using Shouldly;

namespace NextStar.Application.Tests;

public sealed class StarScoreCalculatorTests
{
    [Fact]
    public void Calculates_score_with_explainable_contributions()
    {
        var player = new Player { FirstName = "Test", LastName = "Player", BirthDate = new DateOnly(2005, 1, 1), PrimaryPosition = PlayerPosition.Striker };
        player.Evaluations.Add(new Evaluation { PlayerId = player.Id, Speed = 80, Endurance = 70, Technique = 80, Dribbling = 70, Passing = 60, Shooting = 90, Vision = 70, Tactics = 80, Discipline = 75, Consistency = 85 });
        var result = new StarScoreCalculator().Calculate(player);
        result.PotentialScore.ShouldBeInRange(0, 100);
        result.Breakdown.Count.ShouldBe(10);
        result.Breakdown.Sum(x => x.Contribution).ShouldBe(result.BaseScore, 0.15);
        result.Strengths.ShouldContain("Tir");
        result.DnaCode.ShouldStartWith("ST-");
        result.Pillars.ShouldNotBeNull();
        result.Pillars!.Technique.ShouldBeGreaterThan(60);
    }

    [Fact]
    public void Uncertainty_decreases_as_evaluations_accumulate()
    {
        var player = new Player { BirthDate = new DateOnly(2000, 1, 1), PrimaryPosition = PlayerPosition.CentralMidfielder };
        var calculator = new StarScoreCalculator();
        for (var i = 0; i < 5; i++)
            player.Evaluations.Add(new Evaluation { PlayerId = player.Id, Date = DateTime.UtcNow.AddDays(-i), Passing = 80, Technique = 80, Consistency = 80 });
        calculator.Calculate(player).Uncertainty.ShouldBeLessThan(7);
    }

    [Fact]
    public void Custom_weights_must_sum_to_100()
    {
        var calc = new StarScoreCalculator();
        calc.TrySetWeights(PlayerPosition.Striker, new Dictionary<string, double> { ["Tir"] = 50, ["Vitesse"] = 20 }, out _).ShouldBeFalse();
        calc.TrySetWeights(PlayerPosition.Striker, new Dictionary<string, double> { ["Tir"] = 60, ["Vitesse"] = 40 }, out _).ShouldBeTrue();
        calc.GetEffectiveWeights(PlayerPosition.Striker)["Tir"].ShouldBe(60);
    }

    [Fact]
    public void Insights_computes_pulse_projection_duplicates_and_training_plan()
    {
        var calc = new StarScoreCalculator();
        var insights = new PlayerInsightsService(calc);
        var p = new Player { FirstName = "Aminata", LastName = "Diallo", BirthDate = new DateOnly(2004, 5, 10), PrimaryPosition = PlayerPosition.Winger };
        for (var i = 0; i < 4; i++)
        {
            p.Evaluations.Add(new Evaluation
            {
                PlayerId = p.Id,
                Date = DateTime.UtcNow.AddDays(-(3 - i) * 15),
                Speed = 80 + i * 2, Endurance = 70, Technique = 78 + i, Dribbling = 82 + i * 2,
                Passing = 70, Shooting = 68, Vision = 72, Tactics = 60, Discipline = 75, Consistency = 76
            });
        }

        insights.GetPulse(p).ShouldNotBeNull();
        insights.GetPulse(p)!.Value.ShouldBeGreaterThan(0.5);
        insights.GetProjections(p).Count.ShouldBe(3);
        insights.GetTrainingPlan(p).ShouldNotBeEmpty();

        var dups = insights.FindFuzzyDuplicates("Aminatta", "Dialo", new DateOnly(2004, 5, 10), [p]);
        dups.ShouldNotBeEmpty();
        dups[0].SimilarityPct.ShouldBeGreaterThan(80);
    }

    [Fact]
    public void Career_validator_blocks_overlapping_periods()
    {
        var existing = new List<CareerEntry>
        {
            new() { ClubName = "AS Dakar", StartDate = new DateOnly(2023, 7, 1), EndDate = new DateOnly(2025, 6, 30) }
        };

        CareerValidator.ValidateNoOverlap(existing, new DateOnly(2024, 1, 1), new DateOnly(2024, 12, 31)).IsValid.ShouldBeFalse();
        CareerValidator.ValidateNoOverlap(existing, new DateOnly(2025, 7, 1), null).IsValid.ShouldBeTrue();
    }
}
