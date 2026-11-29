using NextStar.Domain;

namespace NextStar.Engine;

public sealed record ArenaTeam(string Name, int Attack, int Midfield, int Defense, int Chemistry = 70);
public sealed record ArenaEvent(int Minute, string Team, string Type, string Description);
public sealed record ArenaResult(int HomeGoals, int AwayGoals, int Possession, int Shots, int Chances, int Seed, IReadOnlyList<ArenaEvent> Events);

public sealed class ArenaSimulator
{
    public ArenaResult Simulate(ArenaTeam home, ArenaTeam away, int seed = 42)
    {
        var random = new Random(seed);
        var homePower = home.Attack * .42 + home.Midfield * .33 + home.Defense * .25 + home.Chemistry * .05;
        var awayPower = away.Attack * .42 + away.Midfield * .33 + away.Defense * .25 + away.Chemistry * .05;
        var homeGoals = Goals(homePower, away.Defense, random);
        var awayGoals = Goals(awayPower, home.Defense, random);
        var events = new List<ArenaEvent>();
        for (var minute = 7; minute <= 90; minute += random.Next(8, 18))
        {
            var homeMoment = random.NextDouble() < homePower / Math.Max(1, homePower + awayPower);
            var team = homeMoment ? home.Name : away.Name;
            var type = random.Next(0, 4) switch { 0 => "Passe clé", 1 => "Duel", 2 => "Tir", _ => "Récupération" };
            events.Add(new ArenaEvent(minute, team, type, $"{team} prend l'initiative dans le dernier tiers."));
        }
        if (homeGoals > 0) events.Insert(0, new ArenaEvent(random.Next(10, 75), home.Name, "But", $"Finition réussie de {home.Name}."));
        if (awayGoals > 0) events.Insert(0, new ArenaEvent(random.Next(15, 84), away.Name, "But", $"Transition rapide de {away.Name}."));
        return new ArenaResult(homeGoals, awayGoals, Math.Clamp((int)Math.Round(50 + (home.Midfield - away.Midfield) * .18), 35, 65), 12 + random.Next(10), 5 + random.Next(7), seed, events.OrderBy(x => x.Minute).ToList());
    }

    private static int Goals(double attack, int defense, Random random)
    {
        var chance = Math.Clamp(.35 + (attack - defense) / 110, .08, .78);
        return Enumerable.Range(0, 4).Count(_ => random.NextDouble() < chance * .28);
    }
}

public sealed class FormationOptimizer
{
    public IReadOnlyDictionary<string, string> Optimize(PlayerPosition[] squad, string formation)
    {
        var slots = formation switch { "4-4-2" => new[] { "GB", "DC", "DC", "DL", "DD", "MC", "MC", "MG", "MD", "BU", "BU" }, "4-2-3-1" => new[] { "GB", "DC", "DC", "DL", "DD", "MDC", "MDC", "MOC", "MG", "MD", "BU" }, _ => new[] { "GB", "DC", "DC", "DL", "DD", "MDC", "MC", "MC", "AG", "AD", "BU" } };
        return slots.Select((slot, index) => new { slot, index }).ToDictionary(x => x.slot + (x.slot is "DC" or "MC" ? $" {x.index}" : ""), x => x.index < squad.Length ? squad[x.index].ToString() : "À recruter");
    }
}
