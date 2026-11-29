using System.Globalization;
using System.Text;
using NextStar.Domain;

namespace NextStar.Application.Scoring;

public sealed record ProjectionPoint(string Horizon, double Expected, double LowerBound, double UpperBound);

public sealed record SimilarPlayerResult(Player Player, double Score, double SimilarityPct);

public sealed record HiddenValueResult(string Tag, double Delta, bool HasEnoughMatches);

public sealed record TrainingDrill(
    string Criterion,
    string TitleFr,
    string TitleEn,
    string DescriptionFr,
    string DescriptionEn,
    double CurrentValue,
    double PotentialGain,
    string Priority);

public sealed record FuzzyDuplicateResult(Player Candidate, double SimilarityPct);

public sealed record FifaCardStats(int Pace, int Shooting, int Passing, int Dribbling, int Defending, int Physical, bool IsGoalkeeper);

public sealed class StarScoreCalculator
{
    private readonly Dictionary<PlayerPosition, Dictionary<string, double>> customProfiles = new();
    private readonly object profileLock = new();

    private static readonly IReadOnlyDictionary<PlayerPosition, IReadOnlyDictionary<string, double>> DefaultProfiles =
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

    public int WeightsVersion { get; private set; } = 1;

    public bool TrySetWeights(PlayerPosition position, IDictionary<string, double> weights, out string error)
    {
        if (weights.Count == 0)
        {
            error = "La liste des pondérations ne peut pas être vide.";
            return false;
        }
        if (weights.Values.Any(v => v < 0 || v > 100))
        {
            error = "Chaque pondération doit être comprise entre 0 et 100.";
            return false;
        }
        var sum = weights.Values.Sum();
        if (Math.Abs(sum - 100.0) > 0.05)
        {
            error = $"La somme des pondérations doit être égale à 100% (actuellement {sum:0.#}%).";
            return false;
        }

        lock (profileLock)
        {
            customProfiles[position] = new Dictionary<string, double>(weights);
            WeightsVersion++;
        }

        error = string.Empty;
        return true;
    }

    public IReadOnlyDictionary<string, double> GetEffectiveWeights(PlayerPosition position)
    {
        lock (profileLock)
        {
            if (customProfiles.TryGetValue(position, out var custom))
            {
                return new Dictionary<string, double>(custom);
            }
        }
        return DefaultProfiles[position];
    }

    public void ResetWeights()
    {
        lock (profileLock)
        {
            customProfiles.Clear();
            WeightsVersion++;
        }
    }

    public StarScoreResult Calculate(Player player)
    {
        var evaluation = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation { PlayerId = player.Id };
        var weights = GetEffectiveWeights(player.PrimaryPosition);
        var breakdown = weights
            .Select(x =>
            {
                var val = evaluation.Criteria.GetValueOrDefault(x.Key);
                return new ScoreBreakdown(x.Key, x.Value, val, Math.Round(x.Value * val / 100d, 2));
            })
            .ToList();

        var baseScore = breakdown.Sum(x => x.Contribution);
        var ageFactor = player.Age is >= 16 and <= 22
            ? Math.Min(6, (23 - player.Age) * 0.9)
            : player.Age >= 29
                ? Math.Max(-5, -(player.Age - 28) * 0.7)
                : 0;
        var potential = Math.Clamp(baseScore + ageFactor, 0, 100);
        var totalMatches = player.Performances.Sum(x => x.Matches);
        var uncertainty = 12 / Math.Sqrt(1 + player.Evaluations.Count) + (totalMatches < 10 ? 2 : 0);
        var confidence = uncertainty <= 4 ? ConfidenceLevel.High : uncertainty <= 7 ? ConfidenceLevel.Medium : ConfidenceLevel.Low;
        var category = potential >= 90
            ? PotentialCategory.Exceptional
            : potential >= 80
                ? PotentialCategory.HighPotential
                : potential >= 70
                    ? PotentialCategory.Promising
                    : potential >= 60
                        ? PotentialCategory.ToDevelop
                        : PotentialCategory.ToImprove;

        var dominant = breakdown.OrderByDescending(x => x.Value).Take(2).Select(x => ShortCode(x.Criterion));
        var (archetype, rule) = ResolveArchetype(player.PrimaryPosition, evaluation);
        var dna = $"{PositionCode(player.PrimaryPosition)}-{string.Join("-", dominant)}-{Math.Clamp((int)Math.Round(potential), 0, 99):00}";
        var pillars = ComputePillars(player.PrimaryPosition, evaluation, player.Evaluations);

        return new StarScoreResult(
            Math.Round(baseScore, 1),
            Math.Round(ageFactor, 1),
            Math.Round(potential, 1),
            Math.Round(uncertainty, 1),
            confidence,
            category,
            archetype,
            dna,
            breakdown.OrderByDescending(x => x.Contribution).ToList(),
            breakdown.OrderByDescending(x => x.Value).Take(3).Select(x => x.Criterion).ToList(),
            breakdown.OrderBy(x => x.Value).Take(3).Select(x => x.Criterion).ToList(),
            pillars,
            rule);
    }

    public static IReadOnlyDictionary<string, double> GetWeights(PlayerPosition position) => DefaultProfiles[position];

    public static StarPillars ComputePillars(PlayerPosition position, Evaluation e, IReadOnlyList<Evaluation> history)
    {
        double stabilityBonus = 0;
        if (history.Count >= 3)
        {
            var recent = history.OrderByDescending(x => x.Date).Take(4).Select(x => x.Consistency).ToList();
            var avg = recent.Average();
            var variance = recent.Average(v => Math.Pow(v - avg, 2));
            stabilityBonus = Math.Clamp(6 - Math.Sqrt(variance) * 0.5, -4, 6);
        }

        if (position == PlayerPosition.Goalkeeper)
        {
            return new StarPillars(
                Math.Clamp(Math.Round((e.Handling + e.Saves) / 2.0, 1), 0, 100),
                Math.Clamp(Math.Round((e.Reflexes + e.Distribution) / 2.0, 1), 0, 100),
                Math.Clamp(Math.Round((e.Discipline + e.Positioning * 0.8 + 15) / 2.0, 1), 0, 100),
                Math.Clamp(Math.Round(e.Positioning, 1), 0, 100),
                Math.Clamp(Math.Round(e.Consistency + stabilityBonus, 1), 0, 100));
        }

        return new StarPillars(
            Math.Clamp(Math.Round((e.Technique + e.Dribbling + e.Passing + e.Shooting) / 4.0, 1), 0, 100),
            Math.Clamp(Math.Round((e.Speed + e.Endurance) / 2.0, 1), 0, 100),
            Math.Clamp(Math.Round((e.Vision + e.Discipline) / 2.0, 1), 0, 100),
            Math.Clamp(Math.Round(e.Tactics, 1), 0, 100),
            Math.Clamp(Math.Round(e.Consistency + stabilityBonus, 1), 0, 100));
    }

    private static IReadOnlyDictionary<string, double> Weights(params (string Name, double Value)[] values) =>
        values.ToDictionary(x => x.Name, x => x.Value);

    private static string PositionCode(PlayerPosition position) => position switch
    {
        PlayerPosition.Goalkeeper => "GK",
        PlayerPosition.CentreBack => "CB",
        PlayerPosition.FullBack => "FB",
        PlayerPosition.DefensiveMidfielder => "DM",
        PlayerPosition.CentralMidfielder => "CM",
        PlayerPosition.Winger => "WG",
        _ => "ST"
    };

    private static string ShortCode(string criterion) => criterion switch
    {
        "Vitesse" => "SPD",
        "Endurance" => "STA",
        "Technique" => "TEC",
        "Dribble" => "DRI",
        "Passe" => "PAS",
        "Tir" => "SHT",
        "Vision" => "VIS",
        "Tactique" => "TAC",
        "Discipline" => "DIS",
        "Régularité" => "CON",
        "Réflexes" => "REF",
        "Placement" => "POS",
        "Sorties" => "OUT",
        "Arrêts" => "SAV",
        "Jeu au pied" => "KCK",
        _ => "GEN"
    };

    private static (string Name, string Rule) ResolveArchetype(PlayerPosition position, Evaluation e)
    {
        if (position == PlayerPosition.Goalkeeper)
            return ("Gant de fer", "Poste Gardien · Réflexes & Placement dominants");
        if (e.Speed >= 78 && e.Dribbling >= 76 && position is PlayerPosition.Winger or PlayerPosition.FullBack)
            return ("Feu follet", "Vitesse ≥ 78 et Dribble ≥ 76 sur couloir");
        if (position is PlayerPosition.CentreBack or PlayerPosition.DefensiveMidfielder && e.Tactics >= 76 && e.Discipline >= 72)
            return ("Mur défensif", "Tactique ≥ 76 et Discipline ≥ 72 en zone défensive");
        if (e.Shooting >= 78 && e.Shooting >= e.Passing && e.Tactics >= 68)
            return ("Renard des surfaces", "Tir dominant (≥ 78) combiné à l'intelligence tactique");
        if (e.Passing >= 78 && e.Vision >= 76)
            return ("Métronome", "Passe ≥ 78 et Vision de jeu ≥ 76");
        if (e.Endurance >= 78 && e.Discipline >= 72)
            return ("Moteur infatigable", "Endurance ≥ 78 et Discipline ≥ 72");
        if (e.Speed >= 75 && e.Dribbling >= 75)
            return ("Feu follet", "Vitesse ≥ 75 et Dribble ≥ 75");
        return ("Profil polyvalent", "Équilibre homogène sans pôle extrême unique");
    }
}

public sealed class PlayerInsightsService(StarScoreCalculator calculator)
{
    public StarScoreResult GetScore(Player player) => calculator.Calculate(player);

    public double? GetPulse(Player player)
    {
        var values = player.Evaluations.OrderBy(x => x.Date).TakeLast(6).Select((x, i) => (Eval: x, Index: i)).ToList();
        if (values.Count < 3) return null;
        var scores = values.Select(v => (X: (double)v.Index, Y: calculator.Calculate(player.WithEvaluation(v.Eval)).PotentialScore)).ToList();
        var avgX = scores.Average(s => s.X);
        var avgY = scores.Average(s => s.Y);
        var denominator = scores.Sum(s => Math.Pow(s.X - avgX, 2));
        return denominator == 0 ? 0 : Math.Round(scores.Sum(s => (s.X - avgX) * (s.Y - avgY)) / denominator, 2);
    }

    public string GetPulseLabel(double? slope) => slope switch
    {
        null => "Données insuffisantes",
        > 0.5 => "En hausse",
        < -0.5 => "En baisse",
        _ => "Stable"
    };

    public IReadOnlyList<ProjectionPoint> GetProjections(Player player)
    {
        var score = calculator.Calculate(player);
        var slope = GetPulse(player) ?? (player.Age <= 21 ? 0.65 : 0.15);
        var clampedSlope = Math.Clamp(slope, -2.5, 2.8);

        var p6 = Math.Clamp(Math.Round(score.PotentialScore + clampedSlope * 2.2, 1), 35, 99);
        var band6 = Math.Round(score.Uncertainty * 1.35, 1);

        var p12 = Math.Clamp(Math.Round(score.PotentialScore + clampedSlope * 4.0, 1), 35, 99);
        var band12 = Math.Round(score.Uncertainty * 1.85, 1);

        return
        [
            new("Actuel", score.PotentialScore, Math.Max(0, Math.Round(score.PotentialScore - score.Uncertainty, 1)), Math.Min(100, Math.Round(score.PotentialScore + score.Uncertainty, 1))),
            new("+6 mois", p6, Math.Max(0, Math.Round(p6 - band6, 1)), Math.Min(100, Math.Round(p6 + band6, 1))),
            new("+12 mois", p12, Math.Max(0, Math.Round(p12 - band12, 1)), Math.Min(100, Math.Round(p12 + band12, 1)))
        ];
    }

    public HiddenValueResult GetHiddenValue(Player player)
    {
        var matches = player.Performances.Sum(p => p.Matches);
        if (matches < 10) return new("Données insuffisantes", 0, false);

        var score = calculator.Calculate(player);
        var goals = player.Performances.Sum(p => p.Goals);
        var assists = player.Performances.Sum(p => p.Assists);
        var avgRating = player.Performances.Average(p => p.MatchRating);

        var contributionPerMatch = player.PrimaryPosition switch
        {
            PlayerPosition.Striker => (goals * 1.1 + assists * 0.6) / matches,
            PlayerPosition.Winger => (goals * 0.9 + assists * 0.9) / matches,
            PlayerPosition.CentralMidfielder => (goals * 0.7 + assists * 1.1) / matches,
            _ => (goals * 0.5 + assists * 0.7) / matches + 0.18
        };

        var matchPerfIndex = Math.Clamp(avgRating * 10.2 + contributionPerMatch * 22.0, 45, 98);
        var standardizedGap = Math.Round((matchPerfIndex - score.BaseScore) / 5.5, 2);

        var tag = standardizedGap > 1.0 ? "Sous-exploité" : standardizedGap < -1.0 ? "Surcoté" : "Aligné";
        return new(tag, standardizedGap, true);
    }

    public IReadOnlyList<SimilarPlayerResult> FindSimilarPlayers(Player target, IEnumerable<Player> pool, bool samePositionOnly = false, int topK = 3)
    {
        var targetVector = ExtractVector(target);
        var results = new List<SimilarPlayerResult>();

        foreach (var candidate in pool.Where(p => p.Id != target.Id && !p.IsDeleted))
        {
            if (samePositionOnly && candidate.PrimaryPosition != target.PrimaryPosition) continue;
            var candVector = ExtractVector(candidate);
            var sim = CenteredCosineSimilarity(targetVector, candVector);
            var pct = Math.Clamp(Math.Round((sim + 1.0) * 50.0, 1), 0, 99.9);
            results.Add(new(candidate, calculator.Calculate(candidate).PotentialScore, pct));
        }

        return results.OrderByDescending(x => x.SimilarityPct).Take(topK).ToList();
    }

    public IReadOnlyList<TrainingDrill> GetTrainingPlan(Player player)
    {
        var score = calculator.Calculate(player);
        var drills = new List<TrainingDrill>();

        foreach (var item in score.Breakdown.OrderBy(b => b.Value).ThenByDescending(b => b.Weight).Take(4))
        {
            if (item.Value >= 88) continue;
            var gain = Math.Round(Math.Min(10, 88 - item.Value) * item.Weight / 100.0, 2);
            var priority = item.Value < 70 || gain >= 1.5 ? "Haute" : item.Value < 78 ? "Moyenne" : "Optimisation";
            var (tFr, tEn, dFr, dEn) = DrillCatalog(item.Criterion);
            drills.Add(new(item.Criterion, tFr, tEn, dFr, dEn, item.Value, gain, priority));
        }

        return drills.OrderByDescending(d => d.PotentialGain).ToList();
    }

    public IReadOnlyList<FuzzyDuplicateResult> FindFuzzyDuplicates(string firstName, string lastName, DateOnly birthDate, IEnumerable<Player> existing)
    {
        var target = Normalize($"{firstName} {lastName}");
        if (string.IsNullOrWhiteSpace(target)) return [];

        var matches = new List<FuzzyDuplicateResult>();
        foreach (var p in existing.Where(x => !x.IsDeleted))
        {
            var cand = Normalize(p.FullName);
            var dist = Levenshtein(target, cand);
            var maxLen = Math.Max(target.Length, cand.Length);
            var nameSim = maxLen == 0 ? 0 : 1.0 - (double)dist / maxLen;
            var sameDob = birthDate != default && p.BirthDate == birthDate;
            var combined = sameDob ? Math.Min(1.0, nameSim * 0.75 + 0.25) : nameSim;
            if (combined >= 0.72)
            {
                matches.Add(new(p, Math.Round(combined * 100, 1)));
            }
        }

        return matches.OrderByDescending(m => m.SimilarityPct).Take(3).ToList();
    }

    public FifaCardStats ComputeFifaStats(Player player)
    {
        var e = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation();
        if (player.PrimaryPosition == PlayerPosition.Goalkeeper)
        {
            return new(
                (int)Math.Round(e.Reflexes),
                (int)Math.Round(e.Saves),
                (int)Math.Round(e.Handling),
                (int)Math.Round(e.Distribution),
                (int)Math.Round(e.Positioning),
                (int)Math.Round((e.Discipline + e.Consistency) / 2.0),
                true);
        }

        return new(
            (int)Math.Round(e.Speed),
            (int)Math.Round(e.Shooting),
            (int)Math.Round((e.Passing * 0.65 + e.Vision * 0.35)),
            (int)Math.Round((e.Dribbling * 0.55 + e.Technique * 0.45)),
            (int)Math.Round((e.Tactics * 0.6 + e.Discipline * 0.4)),
            (int)Math.Round((e.Endurance * 0.65 + e.Consistency * 0.35)),
            false);
    }

    private static double[] ExtractVector(Player player)
    {
        var e = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation();
        if (player.PrimaryPosition == PlayerPosition.Goalkeeper)
            return [e.Reflexes, e.Positioning, e.Distribution, e.Saves, e.Handling, e.Discipline, e.Consistency];
        return [e.Speed, e.Endurance, e.Technique, e.Dribbling, e.Passing, e.Shooting, e.Vision, e.Tactics, e.Discipline, e.Consistency];
    }

    private static double CenteredCosineSimilarity(double[] a, double[] b)
    {
        var len = Math.Min(a.Length, b.Length);
        if (len == 0) return 0;
        double meanA = a.Take(len).Average(), meanB = b.Take(len).Average();
        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < len; i++)
        {
            var da = a[i] - meanA;
            var db = b[i] - meanB;
            dot += da * db;
            normA += da * da;
            normB += db * db;
        }
        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }

    private static (string Fr, string En, string DescFr, string DescEn) DrillCatalog(string criterion) => criterion switch
    {
        "Vitesse" => ("Explosivité & départs 15m", "Explosiveness & 15m sprints", "Répétitions de sprints lancés avec changements d'appuis et résistance légère.", "Flying sprints with rapid direction changes and light resistance."),
        "Endurance" => ("VMA intermittente 15/15", "High-intensity 15/15 intervals", "Blocs aérobies haute intensité avec ballon pour maintenir la lucidité après la 70e.", "Ball-integrated high-intensity aerobic intervals to sustain output after 70'."),
        "Technique" => ("Maîtrise orientée sous pression", "First-touch under pressure", "Ateliers rondo 4v2 en une touche avec contrôle orienté pied faible.", "One-touch 4v2 rondo drills emphasizing weak-foot directional first touch."),
        "Dribble" => ("Duel 1v1 espaces réduits", "Tight-space 1v1 isolation", "Séquences d'élimination avec feintes de corps et accélération en sortie de dribble.", "Body-feint isolation reps focusing on exit burst speed."),
        "Passe" => ("Cassage de lignes & jeu long", "Line-breaking & switch passing", "Circuits de passes appuyées entre intervalles avec chronomètre de décision.", "Timed progressive passing circuits targeting half-space pockets."),
        "Tir" => ("Finition clinique dans la zone", "Clinical box finishing", "Enchaînements contrôle-frappe pied fort/faible face à un gardien actif.", "First-time and touch-and-shoot finishing sequences against a live keeper."),
        "Vision" => ("Prise d'information 360°", "360° scanning & pre-orientation", "Jeux réduits à couleurs dynamiques exigeant un scan visuel avant réception.", "Dynamic color-cue small-sided games enforcing pre-reception scanning."),
        "Tactique" => ("Lecture de bloc & transitions", "Compact shape & transition drills", "Séquences vidéo + mises en situation 8v8 sur les déclencheurs de pressing.", "Video analysis plus 8v8 situational triggers for pressing and cover."),
        "Discipline" => ("Gestion émotionnelle & duels propres", "Composure & clean tackling", "Exercices de cadrage défensif sans faute sous fatigue chronométrée.", "Timed defensive jockeying drills minimizing reckless fouls under fatigue."),
        "Régularité" => ("Routine de constance match", "Match-to-match consistency routine", "Suivi de charge, récupération ciblée et objectifs mesurables par mi-temps.", "Load monitoring, recovery protocol, and measurable per-half KPIs."),
        "Réflexes" => ("Arrêts réflexes courte distance", "Close-range reaction saves", "Tirs déviés à 6 mètres avec variations de hauteur et rebonds.", "Deflected 6m strikes with varied bounce heights."),
        "Placement" => ("Fermeture d'angles & géométrie", "Angle closure & positioning", "Repères laser sur la ligne de but et déplacements latéraux explosifs.", "Goal-line geometric cues and explosive lateral footwork."),
        "Sorties" => ("Sorties aériennes & 1v1 surface", "Aerial claims & 1v1 sweeping", "Timing de sortie sur centres rentrants et duel au sol face à l'attaquant.", "Cross-claiming timing and low 1v1 smothering drills."),
        "Arrêts" => ("Prise de balle & déviations", "Handling & parry direction", "Séries de frappes lourdes avec orientation sécurisée des renvois.", "Power-shot series focusing on safe parry zones."),
        _ => ("Relance courte & jeu au pied", "Distribution & build-up play", "Relances sous pressing à 2 touches vers les latéraux et le milieu défensif.", "Two-touch distribution under pressure into full-backs and pivot.")
    };

    private static string Normalize(string input)
    {
        var formD = input.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(ch))
                sb.Append(ch);
        }
        return sb.ToString();
    }

    private static int Levenshtein(string a, string b)
    {
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }
        return d[a.Length, b.Length];
    }
}

file static class PlayerExtensions
{
    public static Player WithEvaluation(this Player player, Evaluation evaluation)
    {
        var copy = new Player
        {
            Id = player.Id,
            FirstName = player.FirstName,
            LastName = player.LastName,
            BirthDate = player.BirthDate,
            PrimaryPosition = player.PrimaryPosition
        };
        copy.Evaluations.Add(evaluation);
        return copy;
    }
}
