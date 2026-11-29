using NextStar.Domain;
using NextStar.Engine;
using Shouldly;

namespace NextStar.Engine.Tests;

public sealed class ArenaEngineTests
{
    [Fact]
    public void Same_seed_produces_same_match()
    {
        var simulator = new ArenaSimulator();
        var home = new ArenaTeam("Home", 82, 78, 75);
        var away = new ArenaTeam("Away", 74, 72, 70);
        var first = simulator.Simulate(home, away, 4242);
        var second = simulator.Simulate(home, away, 4242);
        first.HomeGoals.ShouldBe(second.HomeGoals);
        first.AwayGoals.ShouldBe(second.AwayGoals);
        first.Possession.ShouldBe(second.Possession);
        first.Events.Select(x => $"{x.Minute}:{x.Team}:{x.Type}").ShouldBe(second.Events.Select(x => $"{x.Minute}:{x.Team}:{x.Type}"));
    }

    [Fact]
    public void Result_contains_transparent_events()
    {
        var result = new ArenaSimulator().Simulate(new ArenaTeam("Home", 90, 90, 90), new ArenaTeam("Away", 40, 40, 40), 1);
        result.Seed.ShouldBe(1);
        result.Events.ShouldNotBeEmpty();
        result.Possession.ShouldBeInRange(35, 65);
    }

    [Fact]
    public void Monte_carlo_calibration_strong_team_dominates_weak_team()
    {
        var simulator = new ArenaSimulator();
        var report = simulator.RunMonteCarlo(
            new ArenaTeam("Elite 90", 90, 90, 90, 90),
            new ArenaTeam("Weak 40", 40, 40, 40, 50),
            new TacticalInstructions(), "4-3-3", 100, 200);

        report.HomeWinPct.ShouldBeGreaterThan(70);
        report.TopScores.ShouldNotBeEmpty();
        report.Advice.ShouldNotBeEmpty();
    }

    [Fact]
    public void Formation_optimizer_assigns_natural_goalkeeper_and_computes_alternatives()
    {
        var squad = new List<ArenaPlayerInput>
        {
            new(Guid.NewGuid(), "GK1", 1, PlayerPosition.Goalkeeper, null, 85, 60, 70, 75, 50, 70, 40, 70, 82),
            new(Guid.NewGuid(), "CB1", 4, PlayerPosition.CentreBack, null, 82, 74, 78, 75, 60, 74, 45, 72, 85),
            new(Guid.NewGuid(), "CB2", 5, PlayerPosition.CentreBack, null, 81, 72, 77, 74, 58, 73, 45, 70, 84),
            new(Guid.NewGuid(), "FB1", 2, PlayerPosition.FullBack, null, 79, 82, 83, 76, 72, 75, 55, 70, 77),
            new(Guid.NewGuid(), "FB2", 3, PlayerPosition.FullBack, null, 78, 81, 82, 75, 71, 74, 55, 70, 76),
            new(Guid.NewGuid(), "DM1", 6, PlayerPosition.DefensiveMidfielder, null, 80, 70, 82, 78, 68, 81, 60, 79, 84),
            new(Guid.NewGuid(), "CM1", 8, PlayerPosition.CentralMidfielder, null, 84, 75, 81, 84, 76, 86, 72, 85, 80),
            new(Guid.NewGuid(), "CM2", 10, PlayerPosition.CentralMidfielder, null, 83, 76, 80, 83, 77, 85, 74, 84, 79),
            new(Guid.NewGuid(), "WG1", 7, PlayerPosition.Winger, null, 88, 91, 80, 85, 89, 78, 80, 77, 72),
            new(Guid.NewGuid(), "WG2", 11, PlayerPosition.Winger, null, 86, 89, 79, 84, 87, 77, 79, 76, 71),
            new(Guid.NewGuid(), "ST1", 9, PlayerPosition.Striker, null, 85, 82, 76, 80, 76, 71, 89, 73, 79)
        };

        var result = new FormationOptimizer().OptimizeSquad(squad, "4-3-3");
        result.Assignments[0].Player!.PrimaryPosition.ShouldBe(PlayerPosition.Goalkeeper);
        result.OverallRating.ShouldBeGreaterThan(78);
        result.Alternatives.Count.ShouldBe(5);
    }

    [Fact]
    public void Coaching_academy_evaluation_is_deterministic_and_reproducible()
    {
        var engine = new CoachingAcademyEngine();
        var sim = new ArenaSimulator();
        var decision = new CoachingDecision("HOLD_LEAD_70", "5-3-2", new TacticalInstructions(50, 42, 50, TacticalStyle.CounterAttack), "DEF_FRESH", 18);

        var e1 = engine.Evaluate(decision, sim);
        var e2 = engine.Evaluate(decision, sim);

        e1.CoachScore.ShouldBe(e2.CoachScore);
        e1.CoachScore.ShouldBeInRange(20, 100);
        e1.Badge.ShouldNotBeNullOrWhiteSpace();
    }
}
