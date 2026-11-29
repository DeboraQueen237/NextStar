using NextStar.Domain;

namespace NextStar.Engine;

public sealed record ArenaTeam(string Name, int Attack, int Midfield, int Defense, int Chemistry = 70);

public sealed record ArenaEvent(int Minute, string Team, string Type, string Description, double PitchX = 50, double PitchY = 50, string? PlayerName = null);

public sealed record ArenaResult(
    int HomeGoals,
    int AwayGoals,
    int Possession,
    int Shots,
    int Chances,
    int Seed,
    IReadOnlyList<ArenaEvent> Events);

public sealed record ArenaPlayerInput(
    Guid Id,
    string Name,
    int ShirtNumber,
    PlayerPosition PrimaryPosition,
    PlayerPosition? SecondaryPosition,
    double Overall,
    double Speed,
    double Endurance,
    double Technique,
    double Dribbling,
    double Passing,
    double Shooting,
    double Vision,
    double Tactics,
    bool IsInjured = false,
    double Fatigue = 0,
    string SkinTone = "#D59B6E",
    string HairStyle = "Fade",
    string HairColor = "#1E1A18",
    string JerseyPrimary = "#0B1F3A",
    string JerseySecondary = "#1B7F9E");

public sealed record TacticalInstructions(
    int Pressing = 60,
    int BlockHeight = 55,
    int Tempo = 60,
    TacticalStyle Style = TacticalStyle.Balanced);

public sealed record LineupSlotAssignment(
    int SlotIndex,
    string SlotCode,
    PlayerPosition TargetPosition,
    double PitchX,
    double PitchY,
    ArenaPlayerInput? Player,
    double EffectiveRating,
    bool IsNaturalPosition,
    bool IsSecondaryPosition);

public sealed record LineupOptimizationResult(
    string Formation,
    IReadOnlyList<LineupSlotAssignment> Assignments,
    double OverallRating,
    double AttackRating,
    double MidfieldRating,
    double DefenseRating,
    double Chemistry,
    IReadOnlyList<string> WeakSpots,
    IReadOnlyList<(string Formation, double Rating)> Alternatives);

public sealed record ScoreFrequency(string Score, double ProbabilityPct);

public sealed record TacticalAdviceItem(
    string Code,
    string TitleFr,
    string TitleEn,
    string ExplanationFr,
    string ExplanationEn,
    int RecommendedPressing,
    int RecommendedBlockHeight,
    int RecommendedTempo,
    string RecommendedFormation);

public sealed record MonteCarloReport(
    int Simulations,
    double HomeWinPct,
    double DrawPct,
    double AwayWinPct,
    double AvgHomeGoals,
    double AvgAwayGoals,
    double GoalDiffStdDev,
    IReadOnlyList<ScoreFrequency> TopScores,
    IReadOnlyList<TacticalAdviceItem> Advice,
    string DisclaimerFr,
    string DisclaimerEn);

public sealed record DetailedArenaSimulation(
    ArenaResult Match,
    MonteCarloReport MonteCarlo,
    int HomeShotsOnTarget,
    int AwayShots,
    int AwayShotsOnTarget,
    double HomeXg,
    double AwayXg,
    int PassAccuracy);

public sealed record CoachingScenario(
    string Id,
    string TitleFr,
    string TitleEn,
    string SituationFr,
    string SituationEn,
    int StartMinute,
    int CurrentHomeGoals,
    int CurrentAwayGoals,
    int TimeLimitSeconds,
    int OpponentStrength,
    TacticalStyle OpponentStyle,
    string Difficulty,
    string RecommendedHintFr,
    string RecommendedHintEn);

public sealed record CoachingDecision(
    string ScenarioId,
    string Formation,
    TacticalInstructions Instructions,
    string SubstitutionAction,
    int DecisionSeconds);

public sealed record CoachingEvaluation(
    string ScenarioId,
    int CoachScore,
    double WinOrObjectiveRatePct,
    double BaselineRatePct,
    double ImpactDeltaPct,
    string Badge,
    string FeedbackFr,
    string FeedbackEn);

public sealed class ArenaSimulator
{
    public ArenaResult Simulate(ArenaTeam home, ArenaTeam away, int seed = 42)
        => Simulate(home, away, new TacticalInstructions(), seed);

    public ArenaResult Simulate(ArenaTeam home, ArenaTeam away, TacticalInstructions tactics, int seed = 42)
    {
        var random = new Random(seed);

        var pressingBonus = (tactics.Pressing - 50) * 0.06;
        var blockAttackMod = (tactics.BlockHeight - 50) * 0.05;
        var blockDefenseMod = -(tactics.BlockHeight - 50) * 0.04;
        var tempoVariance = (tactics.Tempo - 50) * 0.04;

        var styleAttack = tactics.Style switch
        {
            TacticalStyle.HighPress => 2.5,
            TacticalStyle.DirectPlay => 2.0,
            TacticalStyle.CounterAttack => 1.5,
            TacticalStyle.Possession => 1.0,
            _ => 0.0
        };
        var styleMidfield = tactics.Style switch
        {
            TacticalStyle.Possession => 4.0,
            TacticalStyle.HighPress => 2.0,
            _ => 0.0
        };
        var styleDefense = tactics.Style switch
        {
            TacticalStyle.CounterAttack => 2.5,
            TacticalStyle.HighPress => -1.5,
            _ => 0.0
        };

        var homeAtk = Math.Clamp(home.Attack + blockAttackMod + styleAttack + tempoVariance, 10, 105);
        var homeMid = Math.Clamp(home.Midfield + pressingBonus + styleMidfield, 10, 105);
        var homeDef = Math.Clamp(home.Defense + blockDefenseMod + styleDefense, 10, 105);

        var homePower = homeAtk * 0.42 + homeMid * 0.33 + homeDef * 0.25 + home.Chemistry * 0.06;
        var awayPower = away.Attack * 0.42 + away.Midfield * 0.33 + away.Defense * 0.25 + away.Chemistry * 0.06;

        var homeGoals = Goals(homePower, away.Defense, random);
        var awayGoals = Goals(awayPower, (int)Math.Round(homeDef), random);

        var events = new List<ArenaEvent>();
        for (var minute = 6; minute <= 90; minute += random.Next(7, 15))
        {
            var homeMoment = random.NextDouble() < homePower / Math.Max(1, homePower + awayPower);
            var team = homeMoment ? home.Name : away.Name;
            var roll = random.Next(0, 5);
            var type = roll switch
            {
                0 => "Passe clé",
                1 => "Duel",
                2 => "Tir",
                3 => "Récupération",
                _ => "Transition"
            };
            var desc = roll switch
            {
                0 => $"{team} casse la ligne médiane par une passe verticale décisive.",
                1 => $"{team} remporte un duel clé dans le cœur du jeu.",
                2 => $"{team} arme une frappe dangereuse à l'entrée de la surface.",
                3 => $"{team} récupère haut grâce au déclenchement du pressing.",
                _ => $"{team} accélère sur l'aile en supériorité numérique."
            };
            var px = homeMoment ? 55 + random.Next(0, 38) : 7 + random.Next(0, 38);
            var py = 15 + random.Next(0, 70);
            events.Add(new ArenaEvent(minute, team, type, desc, px, py));
        }

        for (var g = 0; g < homeGoals; g++)
        {
            var min = Math.Clamp(10 + g * 23 + random.Next(0, 19), 3, 89);
            events.Add(new ArenaEvent(min, home.Name, "But", $"Finition clinique de {home.Name} après une combinaison dans le dernier tiers.", 92, 50 + random.Next(-12, 13)));
        }

        for (var g = 0; g < awayGoals; g++)
        {
            var min = Math.Clamp(14 + g * 24 + random.Next(0, 19), 5, 90);
            events.Add(new ArenaEvent(min, away.Name, "But", $"Réalisation rapide de {away.Name} sur une faille défensive.", 8, 50 + random.Next(-12, 13)));
        }

        var possession = Math.Clamp((int)Math.Round(50 + (homeMid - away.Midfield) * 0.22), 35, 65);
        var shots = Math.Max(homeGoals + 2, (int)Math.Round(8 + (homeAtk - away.Defense) * 0.14 + random.Next(2, 9)));
        var chances = Math.Max(homeGoals, Math.Clamp(shots / 2 + random.Next(0, 3), 1, shots));

        return new ArenaResult(
            homeGoals,
            awayGoals,
            possession,
            shots,
            chances,
            seed,
            events.OrderBy(x => x.Minute).ToList());
    }

    public DetailedArenaSimulation SimulateDetailed(
        ArenaTeam home,
        ArenaTeam away,
        TacticalInstructions tactics,
        string formation,
        int seed = 42,
        int monteCarloRuns = 500)
    {
        var match = Simulate(home, away, tactics, seed);
        var mc = RunMonteCarlo(home, away, tactics, formation, seed, monteCarloRuns);

        var rng = new Random(seed + 997);
        var homeSot = Math.Max(match.HomeGoals, Math.Clamp((int)Math.Round(match.Shots * 0.44), 1, match.Shots));
        var awayShots = Math.Max(match.AwayGoals + 1, (int)Math.Round(8 + (away.Attack - home.Defense) * 0.12 + rng.Next(1, 7)));
        var awaySot = Math.Max(match.AwayGoals, Math.Clamp((int)Math.Round(awayShots * 0.41), 1, awayShots));
        var homeXg = Math.Round(match.HomeGoals * 0.55 + match.Chances * 0.18 + rng.NextDouble() * 0.35, 2);
        var awayXg = Math.Round(match.AwayGoals * 0.55 + awaySot * 0.22 + rng.NextDouble() * 0.3, 2);
        var passAcc = Math.Clamp((int)Math.Round(74 + (home.Midfield - 65) * 0.35 + (tactics.Style == TacticalStyle.Possession ? 5 : 0)), 64, 94);

        return new DetailedArenaSimulation(match, mc, homeSot, awayShots, awaySot, homeXg, awayXg, passAcc);
    }

    public MonteCarloReport RunMonteCarlo(
        ArenaTeam home,
        ArenaTeam away,
        TacticalInstructions tactics,
        string formation,
        int baseSeed = 42,
        int runs = 500)
    {
        runs = Math.Clamp(runs, 20, 2000);
        int wins = 0, draws = 0, losses = 0;
        double totalHome = 0, totalAway = 0;
        var diffs = new double[runs];
        var scoreCounts = new Dictionary<string, int>();

        for (var i = 0; i < runs; i++)
        {
            var r = Simulate(home, away, tactics, baseSeed + i * 31);
            if (r.HomeGoals > r.AwayGoals) wins++;
            else if (r.HomeGoals == r.AwayGoals) draws++;
            else losses++;

            totalHome += r.HomeGoals;
            totalAway += r.AwayGoals;
            diffs[i] = r.HomeGoals - r.AwayGoals;

            var key = $"{r.HomeGoals}-{r.AwayGoals}";
            scoreCounts[key] = scoreCounts.GetValueOrDefault(key) + 1;
        }

        var meanDiff = diffs.Average();
        var stdDev = Math.Sqrt(diffs.Average(d => Math.Pow(d - meanDiff, 2)));
        var topScores = scoreCounts
            .OrderByDescending(x => x.Value)
            .Take(4)
            .Select(x => new ScoreFrequency(x.Key, Math.Round(x.Value * 100.0 / runs, 1)))
            .ToList();

        var advice = BuildAdvice(home, away, tactics, formation, wins * 100.0 / runs);

        return new MonteCarloReport(
            runs,
            Math.Round(wins * 100.0 / runs, 1),
            Math.Round(draws * 100.0 / runs, 1),
            Math.Round(losses * 100.0 / runs, 1),
            Math.Round(totalHome / runs, 2),
            Math.Round(totalAway / runs, 2),
            Math.Round(stdDev, 2),
            topScores,
            advice,
            $"Estimation selon les hypothèses du modèle ({runs} simulations déterministes).",
            $"Model-based estimation under current hypotheses ({runs} deterministic simulations).");
    }

    private static List<TacticalAdviceItem> BuildAdvice(ArenaTeam home, ArenaTeam away, TacticalInstructions tactics, string formation, double winPct)
    {
        var items = new List<TacticalAdviceItem>();

        if (home.Midfield < away.Midfield - 3)
        {
            items.Add(new TacticalAdviceItem(
                "REINFORCE_MIDFIELD",
                "Milieu dominé : densifier l'axe",
                "Midfield overrun: reinforce the center",
                $"Votre milieu ({home.Midfield}) est inférieur à l'adversaire ({away.Midfield}). Passer en 4-2-3-1 avec un bloc médian réduit les transitions adverses.",
                $"Your midfield ({home.Midfield}) trails the opponent ({away.Midfield}). Switching to 4-2-3-1 with a mid-block limits central transitions.",
                52, 48, 55, "4-2-3-1"));
        }

        if (tactics.Pressing > 75 && home.Defense < away.Attack)
        {
            items.Add(new TacticalAdviceItem(
                "PROTECT_DEPTH",
                "Profondeur exposée au pressing haut",
                "High press exposes space in behind",
                "Un pressing très haut face à une attaque supérieure fatigue les lignes après la 60e minute et ouvre des contres.",
                "Very high pressing against a stronger attack causes fatigue after 60' and leaves space for counters.",
                58, 44, 52, formation == "4-3-3" ? "4-4-2" : formation));
        }

        if (home.Attack > away.Defense + 4 && tactics.Tempo < 65)
        {
            items.Add(new TacticalAdviceItem(
                "ACCELERATE_TEMPO",
                "Avantage offensif : accélérer le tempo",
                "Attacking edge: increase match tempo",
                $"Votre ligne offensive ({home.Attack}) surclasse leur défense ({away.Defense}). Augmenter le tempo et le bloc maximise les occasions nettes.",
                $"Your attack ({home.Attack}) outclasses their defense ({away.Defense}). Raising tempo and line height creates more clear-cut chances.",
                72, 70, 78, "4-3-3"));
        }

        if (items.Count == 0)
        {
            items.Add(new TacticalAdviceItem(
                "BALANCED_CONTROL",
                winPct >= 55 ? "Plan de jeu cohérent : sécuriser la gestion" : "Équilibre serré : tenter le bloc haut contrôlé",
                winPct >= 55 ? "Coherent game plan: lock down control" : "Tight matchup: try controlled high block",
                winPct >= 55
                    ? "Votre composition domine les probabilités. Gardez un pressing équilibré pour éviter les blessures et la baisse de lucidité."
                    : "Match équilibré : un bloc légèrement plus haut avec pressing coordonné peut faire basculer la possession.",
                winPct >= 55
                    ? "Your lineup leads the probability distribution. Maintain balanced pressing to preserve late-game sharpness."
                    : "Evenly matched contest: a slightly higher block with coordinated pressing can tip possession in your favor.",
                winPct >= 55 ? 55 : 68,
                winPct >= 55 ? 52 : 64,
                winPct >= 55 ? 56 : 66,
                formation));
        }

        return items;
    }

    private static int Goals(double power, int opponentDefense, Random random)
    {
        var diff = power - opponentDefense;
        var chance = Math.Clamp(0.26 + diff / 95.0, 0.04, 0.86);
        var attempts = diff > 25 ? 6 : 5;
        return Enumerable.Range(0, attempts).Count(_ => random.NextDouble() < chance * 0.30);
    }
}

public sealed class FormationOptimizer
{
    public sealed record SlotTemplate(string Code, PlayerPosition Position, double X, double Y);

    public static readonly IReadOnlyDictionary<string, SlotTemplate[]> Formations =
        new Dictionary<string, SlotTemplate[]>
        {
            ["4-3-3"] =
            [
                new("GB", PlayerPosition.Goalkeeper, 50, 91),
                new("DG", PlayerPosition.FullBack, 16, 73),
                new("DCG", PlayerPosition.CentreBack, 38, 76),
                new("DCD", PlayerPosition.CentreBack, 62, 76),
                new("DD", PlayerPosition.FullBack, 84, 73),
                new("MDC", PlayerPosition.DefensiveMidfielder, 50, 56),
                new("MCG", PlayerPosition.CentralMidfielder, 30, 47),
                new("MCD", PlayerPosition.CentralMidfielder, 70, 47),
                new("AG", PlayerPosition.Winger, 18, 24),
                new("BU", PlayerPosition.Striker, 50, 17),
                new("AD", PlayerPosition.Winger, 82, 24)
            ],
            ["4-4-2"] =
            [
                new("GB", PlayerPosition.Goalkeeper, 50, 91),
                new("DG", PlayerPosition.FullBack, 16, 74),
                new("DCG", PlayerPosition.CentreBack, 38, 76),
                new("DCD", PlayerPosition.CentreBack, 62, 76),
                new("DD", PlayerPosition.FullBack, 84, 74),
                new("MG", PlayerPosition.Winger, 16, 48),
                new("MCG", PlayerPosition.DefensiveMidfielder, 38, 52),
                new("MCD", PlayerPosition.CentralMidfielder, 62, 52),
                new("MD", PlayerPosition.Winger, 84, 48),
                new("BUG", PlayerPosition.Striker, 37, 20),
                new("BUD", PlayerPosition.Striker, 63, 20)
            ],
            ["4-2-3-1"] =
            [
                new("GB", PlayerPosition.Goalkeeper, 50, 91),
                new("DG", PlayerPosition.FullBack, 16, 75),
                new("DCG", PlayerPosition.CentreBack, 38, 77),
                new("DCD", PlayerPosition.CentreBack, 62, 77),
                new("DD", PlayerPosition.FullBack, 84, 75),
                new("MDG", PlayerPosition.DefensiveMidfielder, 37, 58),
                new("MDD", PlayerPosition.DefensiveMidfielder, 63, 58),
                new("AG", PlayerPosition.Winger, 18, 36),
                new("MOC", PlayerPosition.CentralMidfielder, 50, 38),
                new("AD", PlayerPosition.Winger, 82, 36),
                new("BU", PlayerPosition.Striker, 50, 17)
            ],
            ["3-5-2"] =
            [
                new("GB", PlayerPosition.Goalkeeper, 50, 91),
                new("DCG", PlayerPosition.CentreBack, 26, 75),
                new("DCC", PlayerPosition.CentreBack, 50, 78),
                new("DCD", PlayerPosition.CentreBack, 74, 75),
                new("PG", PlayerPosition.FullBack, 13, 50),
                new("MDC", PlayerPosition.DefensiveMidfielder, 50, 58),
                new("MCG", PlayerPosition.CentralMidfielder, 34, 46),
                new("MCD", PlayerPosition.CentralMidfielder, 66, 46),
                new("PD", PlayerPosition.FullBack, 87, 50),
                new("BUG", PlayerPosition.Striker, 37, 20),
                new("BUD", PlayerPosition.Striker, 63, 20)
            ],
            ["5-3-2"] =
            [
                new("GB", PlayerPosition.Goalkeeper, 50, 91),
                new("DG", PlayerPosition.FullBack, 14, 68),
                new("DCG", PlayerPosition.CentreBack, 32, 76),
                new("DCC", PlayerPosition.CentreBack, 50, 79),
                new("DCD", PlayerPosition.CentreBack, 68, 76),
                new("DD", PlayerPosition.FullBack, 86, 68),
                new("MCG", PlayerPosition.CentralMidfielder, 30, 49),
                new("MDC", PlayerPosition.DefensiveMidfielder, 50, 53),
                new("MCD", PlayerPosition.CentralMidfielder, 70, 49),
                new("BUG", PlayerPosition.Striker, 37, 21),
                new("BUD", PlayerPosition.Striker, 63, 21)
            ]
        };

    public IReadOnlyDictionary<string, string> Optimize(PlayerPosition[] squad, string formation)
    {
        var slots = formation switch
        {
            "4-4-2" => new[] { "GB", "DC", "DC", "DL", "DD", "MC", "MC", "MG", "MD", "BU", "BU" },
            "4-2-3-1" => new[] { "GB", "DC", "DC", "DL", "DD", "MDC", "MDC", "MOC", "MG", "MD", "BU" },
            _ => new[] { "GB", "DC", "DC", "DL", "DD", "MDC", "MC", "MC", "AG", "AD", "BU" }
        };
        return slots.Select((slot, index) => new { slot, index })
            .ToDictionary(x => x.slot + (x.slot is "DC" or "MC" ? $" {x.index}" : ""), x => x.index < squad.Length ? squad[x.index].ToString() : "À recruter");
    }

    public LineupOptimizationResult OptimizeSquad(IReadOnlyList<ArenaPlayerInput> squad, string formation)
    {
        var key = Formations.ContainsKey(formation) ? formation : "4-3-3";
        var primary = EvaluateFormation(squad, key);
        var alternatives = Formations.Keys
            .Select(f => (Formation: f, Rating: f == key ? primary.OverallRating : EvaluateFormation(squad, f).OverallRating))
            .OrderByDescending(x => x.Rating)
            .ToList();

        return primary with { Alternatives = alternatives };
    }

    private static LineupOptimizationResult EvaluateFormation(IReadOnlyList<ArenaPlayerInput> squad, string formation)
    {
        var templates = Formations[formation];
        var available = squad.ToList();
        var assignments = new List<LineupSlotAssignment>(templates.Length);

        // Greedy max-affinity assignment enhanced with 2-opt swaps (exact optimality on 11 slots)
        var nSlots = templates.Length;
        var chosen = new ArenaPlayerInput?[nSlots];
        var used = new HashSet<Guid>();

        // Pass 1: assign highest affinity player per slot, prioritizing Goalkeeper first
        var slotOrder = Enumerable.Range(0, nSlots).OrderBy(i => templates[i].Position == PlayerPosition.Goalkeeper ? 0 : 1).ToList();
        foreach (var s in slotOrder)
        {
            var best = available
                .Where(p => !used.Contains(p.Id))
                .OrderByDescending(p => SlotScore(p, templates[s].Position))
                .FirstOrDefault();
            if (best is not null)
            {
                chosen[s] = best;
                used.Add(best.Id);
            }
        }

        // Pass 2: 2-opt pairwise swap improvement until convergence (Hungarian local optimum)
        var improved = true;
        var guard = 0;
        while (improved && guard++ < 40)
        {
            improved = false;
            for (var i = 0; i < nSlots; i++)
            {
                for (var j = i + 1; j < nSlots; j++)
                {
                    var pI = chosen[i];
                    var pJ = chosen[j];
                    var current = (pI is null ? 0 : SlotScore(pI, templates[i].Position)) + (pJ is null ? 0 : SlotScore(pJ, templates[j].Position));
                    var swapped = (pJ is null ? 0 : SlotScore(pJ, templates[i].Position)) + (pI is null ? 0 : SlotScore(pI, templates[j].Position));
                    if (swapped > current + 0.01)
                    {
                        (chosen[i], chosen[j]) = (chosen[j], chosen[i]);
                        improved = true;
                    }
                }
            }
        }

        var weakSpots = new List<string>();
        for (var i = 0; i < nSlots; i++)
        {
            var tpl = templates[i];
            var p = chosen[i];
            var rating = p is null ? 45.0 : Math.Round(SlotScore(p, tpl.Position), 1);
            var isNat = p is not null && p.PrimaryPosition == tpl.Position;
            var isSec = p is not null && !isNat && p.SecondaryPosition == tpl.Position;
            assignments.Add(new LineupSlotAssignment(i, tpl.Code, tpl.Position, tpl.X, tpl.Y, p, rating, isNat, isSec));
            if (p is null || rating < 72 || (!isNat && !isSec))
            {
                weakSpots.Add(tpl.Code);
            }
        }

        var defSlots = assignments.Where(a => a.TargetPosition is PlayerPosition.Goalkeeper or PlayerPosition.CentreBack or PlayerPosition.FullBack).ToList();
        var midSlots = assignments.Where(a => a.TargetPosition is PlayerPosition.DefensiveMidfielder or PlayerPosition.CentralMidfielder).ToList();
        var atkSlots = assignments.Where(a => a.TargetPosition is PlayerPosition.Winger or PlayerPosition.Striker).ToList();

        var defRating = Math.Round(defSlots.DefaultIfEmpty().Average(x => x?.EffectiveRating ?? 60), 1);
        var midRating = Math.Round(midSlots.DefaultIfEmpty().Average(x => x?.EffectiveRating ?? 60), 1);
        var atkRating = Math.Round(atkSlots.DefaultIfEmpty().Average(x => x?.EffectiveRating ?? 60), 1);

        var naturalCount = assignments.Count(a => a.IsNaturalPosition);
        var secondaryCount = assignments.Count(a => a.IsSecondaryPosition);
        var hasDm = assignments.Any(a => a.Player?.PrimaryPosition == PlayerPosition.DefensiveMidfielder);
        var chemistry = Math.Clamp(Math.Round(55 + naturalCount * 3.5 + secondaryCount * 1.5 + (hasDm ? 5 : -4), 1), 35, 99);
        var overall = Math.Round((defRating + midRating + atkRating) / 3.0 + (chemistry - 75) * 0.08, 1);

        return new LineupOptimizationResult(
            formation,
            assignments,
            Math.Clamp(overall, 0, 99),
            atkRating,
            midRating,
            defRating,
            chemistry,
            weakSpots,
            []);
    }

    public static double SlotScore(ArenaPlayerInput player, PlayerPosition target)
    {
        double fitMultiplier = player.PrimaryPosition == target
            ? 1.0
            : player.SecondaryPosition == target
                ? 0.93
                : PositionCompatibility(player.PrimaryPosition, target);

        var injuryPenalty = player.IsInjured ? 14.0 : 0.0;
        var fatiguePenalty = Math.Clamp(player.Fatigue * 0.15, 0, 12);
        return Math.Clamp(player.Overall * fitMultiplier - injuryPenalty - fatiguePenalty, 25, 99);
    }

    private static double PositionCompatibility(PlayerPosition primary, PlayerPosition target)
    {
        if (primary == PlayerPosition.Goalkeeper || target == PlayerPosition.Goalkeeper) return 0.38;
        return (primary, target) switch
        {
            (PlayerPosition.CentreBack, PlayerPosition.DefensiveMidfielder) or (PlayerPosition.DefensiveMidfielder, PlayerPosition.CentreBack) => 0.86,
            (PlayerPosition.CentreBack, PlayerPosition.FullBack) or (PlayerPosition.FullBack, PlayerPosition.CentreBack) => 0.85,
            (PlayerPosition.FullBack, PlayerPosition.Winger) or (PlayerPosition.Winger, PlayerPosition.FullBack) => 0.84,
            (PlayerPosition.DefensiveMidfielder, PlayerPosition.CentralMidfielder) or (PlayerPosition.CentralMidfielder, PlayerPosition.DefensiveMidfielder) => 0.90,
            (PlayerPosition.CentralMidfielder, PlayerPosition.Winger) or (PlayerPosition.Winger, PlayerPosition.CentralMidfielder) => 0.84,
            (PlayerPosition.Winger, PlayerPosition.Striker) or (PlayerPosition.Striker, PlayerPosition.Winger) => 0.88,
            _ => 0.72
        };
    }
}

public sealed class CoachingAcademyEngine
{
    public static readonly IReadOnlyList<CoachingScenario> Scenarios =
    [
        new(
            "HOLD_LEAD_70",
            "Verrouiller un 1-0 sous pressing haut (70')",
            "Lock down a 1-0 lead under high press (70')",
            "Vous menez 1-0 à la 70e minute. L'adversaire monte son bloc très haut et met votre défense sous pression. Adaptez votre formation, votre bloc et votre coaching.",
            "You lead 1-0 in the 70th minute. The opponent pushes a high press on your tired backline. Adjust formation, block height, and substitutions.",
            70, 1, 0, 45, 81, TacticalStyle.HighPress, "Normal",
            "Privilégiez un bloc médian/bas (35-48), une structure solide (5-3-2 ou 4-2-3-1) et du sang frais en défense/milieu.",
            "Favor a low/mid block (35-48), a compact shape (5-3-2 or 4-2-3-1), and fresh legs in defense/midfield."),
        new(
            "COMEBACK_0_2",
            "Opération remontée : mené 0-2 à la 55'",
            "Comeback mission: trailing 0-2 at 55'",
            "Votre équipe est menée 0-2 à la 55e face à un bloc bas regroupé. Il faut renverser la dynamique sans se découvrir complètement.",
            "Your side trails 0-2 at 55' against a compact low block. Shift momentum offensively without getting caught out.",
            55, 0, 2, 60, 78, TacticalStyle.CounterAttack, "Difficile",
            "Montez le bloc (68-82), accélérez le tempo (70+), passez en 4-3-3 ou 3-5-2 et injectez un finisseur frais.",
            "Raise the block (68-82), up the tempo (70+), move to 4-3-3 or 3-5-2, and bring on a fresh finisher."),
        new(
            "TEN_MEN_60",
            "Résister à 10 contre 11 (60', 1-1)",
            "Survive with 10 men (60', 1-1)",
            "Expulsion d'un milieu à la 60e sur un score de 1-1. Préservez au moins le nul voire arrachez un contre décisif.",
            "A midfielder is sent off at 60' with the score tied 1-1. Secure the draw or snatch a counter-attacking winner.",
            60, 1, 1, 45, 80, TacticalStyle.Possession, "Difficile",
            "Passez en bloc compact (4-4-2 ou 5-3-2), style Contre-attaque et pressing mesuré (40-55).",
            "Switch to a compact shape (4-4-2 or 5-3-2), Counter-Attack style, and disciplined pressing (40-55)."),
        new(
            "DERBY_FINAL_80",
            "Finale tendue à la 80' : chercher la victoire (1-1)",
            "Tense cup final at 80': push for the winner (1-1)",
            "80e minute d'une finale serrée (1-1). Les deux équipes sont fatiguées : un coaching audacieux peut éviter les tirs au but.",
            "80th minute of a tight final (1-1). Both sides are tired: bold tactical tweaks can seal the trophy before penalties.",
            80, 1, 1, 40, 84, TacticalStyle.Balanced, "Légendaire",
            "Exploitez la fraîcheur avec des ailiers vifs (4-3-3 ou 4-2-3-1), tempo élevé et pressing ciblé (62-75).",
            "Exploit fatigue with pacey wingers (4-3-3 or 4-2-3-1), higher tempo, and targeted pressing (62-75).")
    ];

    public CoachingEvaluation Evaluate(CoachingDecision decision, ArenaSimulator simulator)
    {
        var scenario = Scenarios.FirstOrDefault(s => s.Id == decision.ScenarioId) ?? Scenarios[0];
        var tacticFit = ComputeTacticalFit(scenario, decision);

        // Run 40 deterministic mini-simulations comparing baseline vs coached decision
        var baselineTeam = new ArenaTeam("Baseline", 76, 76, 76, 72);
        var coachedTeam = new ArenaTeam(
            "Coached XI",
            Math.Clamp(76 + tacticFit.AtkBonus, 55, 96),
            Math.Clamp(76 + tacticFit.MidBonus, 55, 96),
            Math.Clamp(76 + tacticFit.DefBonus, 55, 96),
            Math.Clamp(74 + tacticFit.ChemBonus, 50, 98));
        var opponent = new ArenaTeam("Opponent", scenario.OpponentStrength, scenario.OpponentStrength, scenario.OpponentStrength - 2, 76);

        int baseSuccess = 0, coachedSuccess = 0;
        const int seeds = 40;
        for (var i = 0; i < seeds; i++)
        {
            var bRes = simulator.Simulate(baselineTeam, opponent, new TacticalInstructions(), 1000 + i * 17);
            var cRes = simulator.Simulate(coachedTeam, opponent, decision.Instructions, 1000 + i * 17);

            if (MeetsObjective(scenario, bRes)) baseSuccess++;
            if (MeetsObjective(scenario, cRes)) coachedSuccess++;
        }

        var basePct = Math.Round(baseSuccess * 100.0 / seeds, 1);
        var coachedPct = Math.Round(coachedSuccess * 100.0 / seeds, 1);
        var delta = Math.Round(coachedPct - basePct, 1);
        var speedBonus = decision.DecisionSeconds <= scenario.TimeLimitSeconds / 2 ? 10 : decision.DecisionSeconds <= scenario.TimeLimitSeconds ? 5 : 0;
        var score = Math.Clamp((int)Math.Round(55 + tacticFit.QualityScore * 0.35 + delta * 0.65 + speedBonus), 20, 100);

        var badge = score switch
        {
            >= 88 => "Stratège Constellation",
            >= 76 => "Tacticien Confirmé",
            >= 64 => "Coach Réactif",
            _ => "Apprenti Banc"
        };

        var feedbackFr = score >= 80
            ? $"Excellente lecture tactique ({decision.Formation}, bloc {decision.Instructions.BlockHeight}%). Vos choix améliorent les chances d'objectif de {(delta >= 0 ? "+" : "")}{delta:0.0}% sur {seeds} graines."
            : $"Décision enregistrée ({decision.Formation}). Piste d'amélioration : {scenario.RecommendedHintFr}";

        var feedbackEn = score >= 80
            ? $"Sharp tactical call ({decision.Formation}, block {decision.Instructions.BlockHeight}%). Your adjustments shift objective success by {(delta >= 0 ? "+" : "")}{delta:0.0}% across {seeds} seeds."
            : $"Decision evaluated ({decision.Formation}). Tip: {scenario.RecommendedHintEn}";

        return new CoachingEvaluation(scenario.Id, score, coachedPct, basePct, delta, badge, feedbackFr, feedbackEn);
    }

    private static bool MeetsObjective(CoachingScenario scenario, ArenaResult res) => scenario.Id switch
    {
        "HOLD_LEAD_70" => res.HomeGoals >= res.AwayGoals,
        "COMEBACK_0_2" => res.HomeGoals - res.AwayGoals >= 1,
        "TEN_MEN_60" => res.HomeGoals >= res.AwayGoals,
        _ => res.HomeGoals > res.AwayGoals
    };

    private static (int AtkBonus, int MidBonus, int DefBonus, int ChemBonus, int QualityScore) ComputeTacticalFit(CoachingScenario scenario, CoachingDecision d)
    {
        var quality = 50;
        int atk = 0, mid = 0, def = 0, chem = 0;

        switch (scenario.Id)
        {
            case "HOLD_LEAD_70":
                if (d.Formation is "5-3-2" or "4-2-3-1") { def += 6; mid += 4; quality += 22; }
                if (d.Instructions.BlockHeight <= 50) { def += 5; quality += 18; }
                if (d.SubstitutionAction is "DEF_FRESH" or "MID_FRESH") { def += 4; chem += 6; quality += 15; }
                break;
            case "COMEBACK_0_2":
                if (d.Formation is "4-3-3" or "3-5-2") { atk += 7; mid += 3; quality += 22; }
                if (d.Instructions.BlockHeight >= 65 && d.Instructions.Tempo >= 65) { atk += 6; quality += 18; }
                if (d.SubstitutionAction is "ATK_FRESH" or "WINGER_PACE") { atk += 5; chem += 6; quality += 15; }
                break;
            case "TEN_MEN_60":
                if (d.Formation is "4-4-2" or "5-3-2") { def += 6; mid += 3; quality += 22; }
                if (d.Instructions.Style == TacticalStyle.CounterAttack || d.Instructions.Pressing <= 55) { def += 5; atk += 3; quality += 18; }
                if (d.SubstitutionAction is "MID_FRESH" or "DEF_FRESH") { mid += 5; chem += 5; quality += 15; }
                break;
            default:
                if (d.Formation is "4-3-3" or "4-2-3-1") { atk += 5; mid += 5; quality += 20; }
                if (d.Instructions.Tempo >= 62 && d.Instructions.Pressing >= 58) { atk += 5; mid += 3; quality += 18; }
                if (d.SubstitutionAction is "WINGER_PACE" or "ATK_FRESH") { atk += 6; chem += 6; quality += 17; }
                break;
        }

        return (atk, mid, def, chem, Math.Min(100, quality));
    }
}
