using NextStar.Application.Scoring;
using NextStar.Domain;
using NextStar.Shared;

namespace NextStar.Api;

public sealed class PlayerStore
{
    private readonly List<Player> players = Seed();
    private readonly object sync = new();

    public Player? Find(Guid id) => players.FirstOrDefault(x => x.Id == id && !x.IsDeleted);
    public IReadOnlyList<PlayerCardDto> Search(string? query, StarScoreCalculator calculator)
    {
        lock (sync) return players.Where(x => !x.IsDeleted && (string.IsNullOrWhiteSpace(query) || x.FullName.Contains(query, StringComparison.OrdinalIgnoreCase) || x.Club.Contains(query, StringComparison.OrdinalIgnoreCase) || x.PrimaryPosition.ToString().Contains(query, StringComparison.OrdinalIgnoreCase))).Select(x => ToCard(x, calculator)).ToList();
    }
    public DashboardDto Dashboard(StarScoreCalculator calculator)
    {
        var active = players.Where(x => !x.IsDeleted).ToList();
        var cards = active.Select(x => ToCard(x, calculator)).OrderByDescending(x => x.Score).ToList();
        return new DashboardDto(active.Count, 24, Math.Round(cards.DefaultIfEmpty().Average(x => x?.Score ?? 0), 1), 7, cards.Take(3).ToList(), [new("Pulse global", "+8.4%", "Progression moyenne sur 6 semaines", "positive"), new("À surveiller", "3 profils", "Pulse en baisse sur trois évaluations", "warning"), new("Valeur cachée", "12 joueurs", "Potentiel sous-exploité détecté", "info")]);
    }
    public PlayerDetailDto Detail(Player player, StarScoreCalculator calculator) => new(ToCard(player, calculator), ToScore(player, calculator), player.Evaluations.OrderBy(x => x.Date).Select((x, i) => new HistoryPointDto($"Éval. {i + 1}", Math.Round(calculator.Calculate(player.WithOnly(x)).PotentialScore, 1), x.Date.ToString("dd/MM"))).ToList());
    public (Player? Player, Dictionary<string, string[]>? Errors, bool IsValid) Create(CreatePlayerRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName)) return (null, new() { ["name"] = ["Le prénom et le nom sont obligatoires."] }, false);
        if (request.HeightCm is < 140 or > 230 || request.WeightKg is < 35 or > 150) return (null, new() { ["body"] = ["La taille ou le poids n'est pas plausible."] }, false);
        var player = new Player { FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(), BirthDate = request.BirthDate, Nationality = request.Nationality, HeightCm = request.HeightCm, WeightKg = request.WeightKg, PrimaryPosition = request.PrimaryPosition, SecondaryPosition = request.SecondaryPosition, Club = request.Club };
        player.Evaluations.Add(DefaultEvaluation(player.Id, request.PrimaryPosition));
        lock (sync) players.Add(player);
        return (player, null, true);
    }
    public PlayerDetailDto? AddEvaluation(Guid id, CreateEvaluationRequest request)
    {
        var player = Find(id); if (player is null) return null;
        player.Evaluations.Add(new Evaluation { PlayerId = id, Speed = request.Speed, Endurance = request.Endurance, Technique = request.Technique, Dribbling = request.Dribbling, Passing = request.Passing, Shooting = request.Shooting, Vision = request.Vision, Tactics = request.Tactics, Discipline = request.Discipline, Consistency = request.Consistency, Comment = request.Comment });
        player.UpdatedAt = DateTime.UtcNow;
        return Detail(player, new StarScoreCalculator());
    }
    public bool Archive(Guid id) { var player = Find(id); if (player is null) return false; player.IsDeleted = true; return true; }

    private static PlayerCardDto ToCard(Player player, StarScoreCalculator calculator)
    {
        var score = calculator.Calculate(player);
        var initials = string.Concat(player.FirstName.FirstOrDefault(), player.LastName.FirstOrDefault()).ToUpperInvariant();
        return new PlayerCardDto(player.Id, player.FullName, initials, player.Age, player.Nationality, player.Club, Position(player.PrimaryPosition), player.Status.ToString(), score.PotentialScore, 1.8, score.Category.ToString(), score.Archetype, score.DnaCode, player.Evaluations.Count, player.Performances.Sum(x => x.Matches), player.PrimaryPosition switch { PlayerPosition.Goalkeeper => "gold", PlayerPosition.CentreBack or PlayerPosition.FullBack => "cyan", _ => "violet" });
    }
    private static ScoreDto ToScore(Player player, StarScoreCalculator calculator)
    {
        var score = calculator.Calculate(player);
        return new ScoreDto(score.BaseScore, score.AgeFactor, score.PotentialScore, score.Uncertainty, score.Confidence.ToString(), score.Category.ToString(), score.Archetype, score.DnaCode, score.Breakdown.Select(x => new BreakdownDto(x.Criterion, x.Weight, x.Value, x.Contribution)).ToList(), score.Strengths, score.Weaknesses);
    }
    private static string Position(PlayerPosition p) => p switch { PlayerPosition.Goalkeeper => "Gardien", PlayerPosition.CentreBack => "Défenseur central", PlayerPosition.FullBack => "Latéral", PlayerPosition.DefensiveMidfielder => "Milieu défensif", PlayerPosition.CentralMidfielder => "Relayeur", PlayerPosition.Winger => "Ailier", _ => "Avant-centre" };
    private static Evaluation DefaultEvaluation(Guid id, PlayerPosition position) => new() { PlayerId = id, Speed = position == PlayerPosition.Winger ? 86 : 72, Endurance = 75, Technique = 78, Dribbling = 73, Passing = 80, Shooting = position == PlayerPosition.Striker ? 88 : 68, Vision = 77, Tactics = 74, Discipline = 82, Consistency = 79, Reflexes = position == PlayerPosition.Goalkeeper ? 84 : 20, Positioning = position == PlayerPosition.Goalkeeper ? 82 : 20, Distribution = position == PlayerPosition.Goalkeeper ? 75 : 20, Saves = position == PlayerPosition.Goalkeeper ? 81 : 20, Handling = position == PlayerPosition.Goalkeeper ? 73 : 20 };
    private static List<Player> Seed()
    {
        var data = new[] { ("Aminata", "Diallo", "Sénégal", "AS Dakar", PlayerPosition.Winger, 92d), ("Léo", "Martin", "France", "Lyon Academy", PlayerPosition.CentralMidfielder, 86d), ("Nora", "Benali", "Maroc", "Racing Club", PlayerPosition.CentreBack, 81d), ("Moussa", "Traoré", "Mali", "Bamako FC", PlayerPosition.Striker, 78d), ("Inès", "Robert", "France", "Montpellier", PlayerPosition.Goalkeeper, 88d) };
        return data.Select((x, i) => { var p = new Player { FirstName = x.Item1, LastName = x.Item2, Nationality = x.Item3, Club = x.Item4, PrimaryPosition = x.Item5, BirthDate = new DateOnly(2000 + i, 2 + i, 12), HeightCm = 166 + i * 4, WeightKg = 58 + i * 3 }; var goalkeeper = x.Item5 == PlayerPosition.Goalkeeper; p.Evaluations.Add(new Evaluation { PlayerId = p.Id, Speed = x.Item5 == PlayerPosition.Winger ? x.Item6 : 70 + i * 3, Endurance = 72 + i * 2, Technique = x.Item6 - 2, Dribbling = x.Item6 - 6, Passing = x.Item6 - 4, Shooting = x.Item5 == PlayerPosition.Striker ? x.Item6 : 64 + i * 3, Vision = x.Item6 - 8, Tactics = x.Item6 - 10, Discipline = 76 + i, Consistency = 74 + i, Reflexes = goalkeeper ? 88 : 0, Positioning = goalkeeper ? 84 : 0, Distribution = goalkeeper ? 78 : 0, Saves = goalkeeper ? 86 : 0, Handling = goalkeeper ? 82 : 0 }); p.Performances.Add(new Performance { Matches = 18 + i * 4, Minutes = 900 + i * 200, Goals = i + 1, Assists = 3 + i, MatchRating = 6.8 + i * .2 }); return p; }).ToList();
    }
}

file static class PlayerStoreExtensions
{
    public static Player WithOnly(this Player player, Evaluation evaluation)
    {
        var copy = new Player { Id = player.Id, FirstName = player.FirstName, LastName = player.LastName, BirthDate = player.BirthDate, PrimaryPosition = player.PrimaryPosition };
        copy.Evaluations.Add(evaluation); return copy;
    }
}
