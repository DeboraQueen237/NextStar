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
}
