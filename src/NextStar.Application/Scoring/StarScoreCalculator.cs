using NextStar.Domain;

namespace NextStar.Application.Scoring;

public sealed class StarScoreCalculator
{
    private static readonly IReadOnlyDictionary<PlayerPosition, IReadOnlyDictionary<string, double>> Profiles =
        new Dictionary<PlayerPosition, IReadOnlyDictionary<string, double>>
        {
            [PlayerPosition.Goalkeeper] = Weights(("Réflexes", 25), ("Placement", 22), ("Sorties", 15), ("Arrêts", 18), ("Jeu au pied", 5), ("Discipline", 8), ("Régularité", 7)),
            [PlayerPosition.CentreBack] = Weights(("Vitesse", 8), ("Endurance", 10), ("Technique", 8), ("Dribble", 2), ("Passe", 12), ("Tir", 2), ("Vision", 10), ("Tactique", 22), ("Discipline", 12), ("Régularité", 14)),
            [PlayerPosition.FullBack] = Weights(("Vitesse", 15), ("Endurance", 17), ("Technique", 10), ("Dribble", 8), ("Passe", 12), ("Tir", 3), ("Vision", 8), ("Tactique", 12), ("Discipline", 8), ("Régularité", 7)),
            [PlayerPosition.DefensiveMidfielder] = Weights(("Vitesse", 5), ("Endurance", 14), ("Technique", 12), ("Dribble", 4), ("Passe", 17), ("Tir", 3), ("Vision", 13), ("Tactique", 18), ("Discipline", 8), ("Régularité", 6)),
            [PlayerPosition.CentralMidfielder] = Weights(("Vitesse", 8), ("Endurance", 14), ("Technique", 15), ("Dribble", 8), ("Passe", 17), ("Tir", 8), ("Vision", 12), ("Tactique", 8), ("Discipline", 4), ("Régularité", 6)),
            [PlayerPosition.Winger] = Weights(("Vitesse", 20), ("Endurance", 8), ("Technique", 12), ("Dribble", 17), ("Passe", 10), ("Tir", 10), ("Vision", 8), ("Tactique", 5), ("Discipline", 3), ("Régularité", 7)),
            [PlayerPosition.Striker] = Weights(("Vitesse", 14), ("Endurance", 7), ("Technique", 10), ("Dribble", 7), ("Passe", 5), ("Tir", 22), ("Vision", 7), ("Tactique", 10), ("Discipline", 5), ("Régularité", 13))
        };

    public StarScoreResult Calculate(Player player)
    {
        var evaluation = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation { PlayerId = player.Id };
        var weights = Profiles[player.PrimaryPosition];
        var breakdown = weights.Select(x => new ScoreBreakdown(x.Key, x.Value, evaluation.Criteria.GetValueOrDefault(x.Key), x.Value * evaluation.Criteria.GetValueOrDefault(x.Key) / 100d)).ToList();
        var baseScore = breakdown.Sum(x => x.Contribution);
        var ageFactor = player.Age is >= 16 and <= 22 ? Math.Min(6, (23 - player.Age) * .9) : player.Age >= 29 ? Math.Max(-5, -(player.Age - 28) * .7) : 0;
        var potential = Math.Clamp(baseScore + ageFactor, 0, 100);
        var uncertainty = 12 / Math.Sqrt(1 + player.Evaluations.Count) + (player.Performances.Sum(x => x.Matches) < 10 ? 2 : 0);
        var confidence = uncertainty <= 4 ? ConfidenceLevel.High : uncertainty <= 7 ? ConfidenceLevel.Medium : ConfidenceLevel.Low;
        var category = potential >= 90 ? PotentialCategory.Exceptional : potential >= 80 ? PotentialCategory.HighPotential : potential >= 70 ? PotentialCategory.Promising : potential >= 60 ? PotentialCategory.ToDevelop : PotentialCategory.ToImprove;
        var dominant = breakdown.OrderByDescending(x => x.Value).Take(2).Select(x => ShortCode(x.Criterion));
        var archetype = ResolveArchetype(player.PrimaryPosition, evaluation);
        var dna = $"{PositionCode(player.PrimaryPosition)}-{string.Join("-", dominant)}-{Math.Clamp((int)Math.Round(potential), 0, 99):00}";
        return new StarScoreResult(Math.Round(baseScore, 1), Math.Round(ageFactor, 1), Math.Round(potential, 1), Math.Round(uncertainty, 1), confidence, category, archetype, dna, breakdown.OrderByDescending(x => x.Contribution).ToList(), breakdown.OrderByDescending(x => x.Value).Take(3).Select(x => x.Criterion).ToList(), breakdown.OrderBy(x => x.Value).Take(3).Select(x => x.Criterion).ToList());
    }

    public static IReadOnlyDictionary<string, double> GetWeights(PlayerPosition position) => Profiles[position];

    private static IReadOnlyDictionary<string, double> Weights(params (string Name, double Value)[] values) => values.ToDictionary(x => x.Name, x => x.Value);
    private static string PositionCode(PlayerPosition position) => position switch { PlayerPosition.Goalkeeper => "GK", PlayerPosition.CentreBack => "CB", PlayerPosition.FullBack => "FB", PlayerPosition.DefensiveMidfielder => "DM", PlayerPosition.CentralMidfielder => "CM", PlayerPosition.Winger => "WG", _ => "ST" };
    private static string ShortCode(string criterion) => criterion switch { "Vitesse" => "SPD", "Endurance" => "STA", "Technique" => "TEC", "Dribble" => "DRI", "Passe" => "PAS", "Tir" => "SHT", "Vision" => "VIS", "Tactique" => "TAC", "Discipline" => "DIS", "Régularité" => "CON", _ => "GK" };
    private static string ResolveArchetype(PlayerPosition position, Evaluation e) => position == PlayerPosition.Goalkeeper ? "Gant de fer" : e.Shooting >= e.Tactics && e.Shooting >= e.Passing ? "Renard des surfaces" : e.Passing >= e.Vision ? "Métronome" : e.Endurance >= 75 && e.Discipline >= 70 ? "Moteur infatigable" : position is PlayerPosition.CentreBack or PlayerPosition.DefensiveMidfielder && e.Tactics >= 75 ? "Mur défensif" : e.Speed >= 75 && e.Dribbling >= 75 ? "Feu follet" : "Profil polyvalent";
}

public sealed class PlayerInsightsService(StarScoreCalculator calculator)
{
    public StarScoreResult GetScore(Player player) => calculator.Calculate(player);
    public double? GetPulse(Player player)
    {
        var values = player.Evaluations.OrderBy(x => x.Date).TakeLast(6).Select((x, i) => (x, i)).ToList();
        if (values.Count < 3) return null;
        var avgX = values.Average(x => x.i); var avgY = values.Average(x => calculator.Calculate(player.WithEvaluation(x.x)).PotentialScore);
        var denominator = values.Sum(x => Math.Pow(x.i - avgX, 2));
        return denominator == 0 ? 0 : values.Sum(x => (x.i - avgX) * (calculator.Calculate(player.WithEvaluation(x.x)).PotentialScore - avgY)) / denominator;
    }
}

file static class PlayerExtensions
{
    public static Player WithEvaluation(this Player player, Evaluation evaluation)
    {
        var copy = new Player { Id = player.Id, FirstName = player.FirstName, LastName = player.LastName, BirthDate = player.BirthDate, PrimaryPosition = player.PrimaryPosition };
        copy.Evaluations.Add(evaluation); return copy;
    }
}
