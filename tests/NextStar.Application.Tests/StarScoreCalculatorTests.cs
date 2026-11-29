using NextStar.Application.Scoring;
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
        result.Breakdown.Sum(x => x.Contribution).ShouldBe(result.BaseScore, 0.01);
        result.Strengths.ShouldContain("Tir");
        result.DnaCode.ShouldStartWith("ST-");
    }

    [Fact]
    public void Uncertainty_decreases_as_evaluations_accumulate()
    {
        var player = new Player { BirthDate = new DateOnly(2000, 1, 1), PrimaryPosition = PlayerPosition.CentralMidfielder };
        var calculator = new StarScoreCalculator();
        for (var i = 0; i < 5; i++) player.Evaluations.Add(new Evaluation { PlayerId = player.Id, Date = DateTime.UtcNow.AddDays(-i), Passing = 80, Technique = 80, Consistency = 80 });
        calculator.Calculate(player).Uncertainty.ShouldBeLessThan(7);
    }
}
