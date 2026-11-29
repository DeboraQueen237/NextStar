using System.Globalization;
using NextStar.Application.Scoring;
using NextStar.Application.Validation;
using NextStar.Domain;
using NextStar.Engine;
using NextStar.Shared;

namespace NextStar.Client.Services;

public sealed class LocalFallbackStore
{
    private readonly StarScoreCalculator calculator = new();
    private readonly PlayerInsightsService insights;
    private readonly ArenaSimulator simulator = new();
    private readonly CoachingAcademyEngine coaching = new();
    private readonly List<Player> players;
    private readonly List<ScoutObservation> observations = [];
    private readonly List<AlertItem> alerts = [];
    private readonly List<AuditLogEntry> audits = [];
    private readonly List<CoachSessionRecord> coachHistory = [];

    public LocalFallbackStore()
    {
        insights = new PlayerInsightsService(calculator);
        players = SeedPlayers();
        SeedAux();
    }

    public DashboardDto GetDashboard()
    {
        var active = players.Where(x => !x.IsDeleted).ToList();
        var cards = active.Select(ToCard).OrderByDescending(x => x.Score).ToList();
        var unread = alerts.Where(a => !a.IsRead).ToList();
        var avg = Math.Round(cards.DefaultIfEmpty().Average(x => x?.Score ?? 0), 1);
        var hidden = cards.Where(c => c.HiddenValueTag == "Sous-exploité").Take(4).ToList();
        if (hidden.Count < 3) hidden = cards.OrderByDescending(c => c.Trend).Take(3).ToList();

        return new DashboardDto(
            active.Count, 22, avg, unread.Count, unread.Count(a => a.Severity == AlertSeverity.Urgent),
            cards.Take(4).ToList(),
            [
                new("Pulse académie", "Academy Pulse", "+8.4%", "Progression moyenne sur 6 semaines", "Average progression over 6 weeks", "positive"),
                new("Points de vigilance", "Watchlist Alerts", $"{unread.Count} alertes", "Blessures longues, fins de contrat et Pulse", "Long injuries, contracts, and Pulse dips", "warning"),
                new("Valeur cachée", "Hidden Value", $"{hidden.Count} pépites", "Rendement match supérieur au StarScore", "Match output exceeds current StarScore", "info")
            ],
            [72.4, 74.1, 75.8, 76.2, 78.9, 80.4, avg],
            alerts.Select(a => new AlertDto(a.Id, a.PlayerId, a.PlayerName, a.Type, a.MessageFr, a.MessageEn, a.Severity.ToString(), a.CreatedAt, a.IsRead)).ToList(),
            hidden);
    }

    public List<PlayerCardDto> SearchPlayers(string? query, string? position, string? status, bool includeDeleted)
    {
        var cards = players.Where(x => includeDeleted || !x.IsDeleted).Select(ToCard).ToList();
        if (!string.IsNullOrWhiteSpace(query))
            cards = cards.Where(x => x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) || x.Club.Contains(query, StringComparison.OrdinalIgnoreCase) || x.DnaCode.Contains(query, StringComparison.OrdinalIgnoreCase) || x.Position.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(position))
            cards = cards.Where(x => x.Position.Equals(position, StringComparison.OrdinalIgnoreCase) || x.PositionEnum.ToString().Equals(position, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(status))
            cards = cards.Where(x => x.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
        return cards.OrderByDescending(x => x.Score).ToList();
    }

    public PlayerDetailDto? GetPlayerDetail(Guid id)
    {
        var p = players.FirstOrDefault(x => x.Id == id) ?? players.FirstOrDefault(x => !x.IsDeleted);
        return p is null ? null : BuildDetail(p);
    }

    public List<DuplicateMatchDto> CheckDuplicates(string first, string last, DateOnly dob) =>
        insights.FindFuzzyDuplicates(first, last, dob, players)
            .Select(m => new DuplicateMatchDto(m.Candidate.Id, m.Candidate.FullName, m.Candidate.Club, m.Candidate.BirthDate, m.SimilarityPct))
            .ToList();

    public (PlayerCardDto? Player, string? Error) CreatePlayer(CreatePlayerRequest req)
    {
        var avatar = req.Avatar is not null ? ToAvatarModel(req.Avatar) : AvatarProfile.FromSeed(Guid.NewGuid(), req.PrimaryPosition, req.ShirtNumber, req.Nationality);
        var p = new Player
        {
            FirstName = req.FirstName.Trim(), LastName = req.LastName.Trim(), BirthDate = req.BirthDate,
            Nationality = string.IsNullOrWhiteSpace(req.Nationality) ? "France" : req.Nationality.Trim(),
            HeightCm = req.HeightCm, WeightKg = req.WeightKg, PrimaryPosition = req.PrimaryPosition,
            SecondaryPosition = req.SecondaryPosition, Club = string.IsNullOrWhiteSpace(req.Club) ? "Académie NextStar" : req.Club.Trim(),
            PreferredFoot = req.PreferredFoot, ShirtNumber = req.ShirtNumber > 0 ? req.ShirtNumber : avatar.ShirtNumber,
            MarketValueEur = req.MarketValueEur, ContractEndDate = req.ContractEndDate, Avatar = avatar
        };
        var val = new PlayerValidator().Validate(p);
        if (!val.IsValid) return (null, string.Join(" ", val.Errors.Select(e => e.ErrorMessage)));
        p.Evaluations.Add(new Evaluation { PlayerId = p.Id, Speed = 78, Endurance = 76, Technique = 79, Dribbling = 76, Passing = 77, Shooting = 74, Vision = 75, Tactics = 74, Discipline = 80, Consistency = 78, Reflexes = p.PrimaryPosition == PlayerPosition.Goalkeeper ? 83 : 20, Positioning = p.PrimaryPosition == PlayerPosition.Goalkeeper ? 81 : 20, Distribution = p.PrimaryPosition == PlayerPosition.Goalkeeper ? 76 : 20, Saves = p.PrimaryPosition == PlayerPosition.Goalkeeper ? 82 : 20, Handling = p.PrimaryPosition == PlayerPosition.Goalkeeper ? 75 : 20, Comment = "Évaluation initiale." });
        p.Performances.Add(new Performance { PlayerId = p.Id, Club = p.Club, Matches = 12, Minutes = 940, Goals = 4, Assists = 3, MatchRating = 7.2 });
        p.Careers.Add(new CareerEntry { PlayerId = p.Id, ClubName = p.Club, Country = p.Nationality, StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-6)), ArrivalType = ArrivalType.Academy });
        players.Insert(0, p);
        audits.Insert(0, new AuditLogEntry { Action = "CREATE", EntityType = "Player", EntityId = p.Id.ToString(), Summary = $"Création locale de {p.FullName}." });
        return (ToCard(p), null);
    }

    public (PlayerDetailDto? Detail, string? Error) UpdatePlayer(Guid id, UpdatePlayerRequest req)
    {
        var p = players.FirstOrDefault(x => x.Id == id);
        if (p is null) return (null, "Introuvable");
        p.FirstName = req.FirstName.Trim(); p.LastName = req.LastName.Trim(); p.BirthDate = req.BirthDate;
        p.Nationality = req.Nationality.Trim(); p.HeightCm = req.HeightCm; p.WeightKg = req.WeightKg;
        p.PrimaryPosition = req.PrimaryPosition; p.SecondaryPosition = req.SecondaryPosition; p.Club = req.Club.Trim();
        p.Status = req.Status; p.PreferredFoot = req.PreferredFoot; p.ShirtNumber = req.ShirtNumber;
        p.MarketValueEur = req.MarketValueEur; p.ContractEndDate = req.ContractEndDate;
        if (req.Avatar is not null) p.Avatar = ToAvatarModel(req.Avatar);
        audits.Insert(0, new AuditLogEntry { Action = "UPDATE", EntityType = "Player", EntityId = p.Id.ToString(), Summary = $"Mise à jour profil & avatar de {p.FullName}." });
        return (BuildDetail(p), null);
    }

    public bool ArchivePlayer(Guid id) { var p = players.FirstOrDefault(x => x.Id == id); if (p is null) return false; p.IsDeleted = true; p.Status = PlayerStatus.Archived; return true; }
    public bool RestorePlayer(Guid id) { var p = players.FirstOrDefault(x => x.Id == id); if (p is null) return false; p.IsDeleted = false; p.Status = PlayerStatus.Active; return true; }

    public PlayerDetailDto? AddEvaluation(Guid id, CreateEvaluationRequest req)
    {
        var p = players.FirstOrDefault(x => x.Id == id); if (p is null) return null;
        p.Evaluations.Add(new Evaluation { PlayerId = id, EvaluatorName = req.EvaluatorName, Speed = req.Speed, Endurance = req.Endurance, Technique = req.Technique, Dribbling = req.Dribbling, Passing = req.Passing, Shooting = req.Shooting, Vision = req.Vision, Tactics = req.Tactics, Discipline = req.Discipline, Consistency = req.Consistency, Reflexes = req.Reflexes, Positioning = req.Positioning, Distribution = req.Distribution, Saves = req.Saves, Handling = req.Handling, Comment = req.Comment });
        return BuildDetail(p);
    }

    public (PlayerDetailDto? Detail, string? Error) AddCareer(Guid id, CreateCareerEntryRequest req)
    {
        var p = players.FirstOrDefault(x => x.Id == id); if (p is null) return (null, "Introuvable");
        var (ok, err) = CareerValidator.ValidateNoOverlap(p.Careers, req.StartDate, req.EndDate);
        if (!ok) return (null, err);
        p.Careers.Add(new CareerEntry { PlayerId = id, ClubName = req.ClubName, Country = req.Country, StartDate = req.StartDate, EndDate = req.EndDate, ArrivalType = req.ArrivalType, TransferFeeEur = req.TransferFeeEur, Notes = req.Notes });
        return (BuildDetail(p), null);
    }

    public (PlayerDetailDto? Detail, string? Error) AddInjury(Guid id, CreateInjuryRequest req)
    {
        var p = players.FirstOrDefault(x => x.Id == id); if (p is null) return (null, "Introuvable");
        if (req.EndDate.HasValue && req.EndDate.Value < req.StartDate) return (null, "Date de fin invalide.");
        p.Injuries.Add(new InjuryRecord { PlayerId = id, Type = req.Type, Severity = req.Severity, StartDate = req.StartDate, EndDate = req.EndDate, Notes = req.Notes });
        if (!req.EndDate.HasValue) p.Status = PlayerStatus.Injured;
        return (BuildDetail(p), null);
    }

    public PlayerDetailDto? AddAward(Guid id, CreateAwardRequest req)
    {
        var p = players.FirstOrDefault(x => x.Id == id); if (p is null) return null;
        p.Awards.Add(new AwardRecord { PlayerId = id, Season = req.Season, Title = req.Title, Level = req.Level, Date = req.Date });
        return BuildDetail(p);
    }

    public List<ScoutObservationDto> GetObservations() => EnrichObs(observations);

    public ScoutObservationDto? AddObservation(CreateScoutObservationRequest req)
    {
        var p = players.FirstOrDefault(x => x.Id == req.PlayerId); if (p is null) return null;
        var o = new ScoutObservation { PlayerId = req.PlayerId, PlayerName = p.FullName, ScoutName = req.ScoutName, ScoutWeight = req.ScoutWeight, Context = req.Context, OverallNote = req.OverallNote, TechnicalNote = req.TechnicalNote, PhysicalNote = req.PhysicalNote, TacticalNote = req.TacticalNote, MentalNote = req.MentalNote, Comment = req.Comment, Location = req.Location };
        observations.Insert(0, o);
        p.ScoutObservations.Insert(0, o);
        return EnrichObs(observations).First(x => x.Id == o.Id);
    }

    public List<AlertDto> GetAlerts() => alerts.Select(a => new AlertDto(a.Id, a.PlayerId, a.PlayerName, a.Type, a.MessageFr, a.MessageEn, a.Severity.ToString(), a.CreatedAt, a.IsRead)).ToList();
    public void MarkAlertRead(Guid id) { var a = alerts.FirstOrDefault(x => x.Id == id); if (a is not null) a.ReadAt = DateTime.UtcNow; }
    public void MarkAllAlertsRead() { foreach (var a in alerts) a.ReadAt = DateTime.UtcNow; }

    public List<WeightProfileDto> GetWeightProfiles() => Enum.GetValues<PlayerPosition>().Select(p => new WeightProfileDto(p, new Dictionary<string, double>(calculator.GetEffectiveWeights(p)), calculator.WeightsVersion)).ToList();
    public (List<WeightProfileDto>? Profiles, string? Error) SaveWeightProfile(PlayerPosition pos, Dictionary<string, double> weights)
        => calculator.TrySetWeights(pos, weights, out var err) ? (GetWeightProfiles(), null) : (null, err);
    public List<WeightProfileDto> ResetWeights() { calculator.ResetWeights(); return GetWeightProfiles(); }
    public List<AuditLogDto> GetAuditLogs() => audits.Select(x => new AuditLogDto(x.Id, x.UserName, x.Role, x.Action, x.EntityType, x.EntityId, x.Summary, x.Timestamp)).ToList();

    public SimulationDto SimulateArena(SimulationRequest req)
    {
        Enum.TryParse<TacticalStyle>(req.Style, true, out var style);
        var det = simulator.SimulateDetailed(
            new ArenaTeam(req.HomeTeamName, req.HomeStrength, Math.Max(40, req.HomeStrength - 2), Math.Max(40, req.HomeStrength - 4), 78),
            new ArenaTeam(req.AwayTeamName, Math.Max(40, req.AwayStrength - 1), req.AwayStrength, Math.Max(40, req.AwayStrength - 3), 74),
            new TacticalInstructions(req.Pressing, req.BlockHeight, req.Tempo, style),
            req.Formation, req.Seed, req.MonteCarloRuns);

        var mc = new MonteCarloDto(det.MonteCarlo.Simulations, det.MonteCarlo.HomeWinPct, det.MonteCarlo.DrawPct, det.MonteCarlo.AwayWinPct, det.MonteCarlo.AvgHomeGoals, det.MonteCarlo.AvgAwayGoals, det.MonteCarlo.GoalDiffStdDev,
            det.MonteCarlo.TopScores.Select(s => new ScoreProbDto(s.Score, s.ProbabilityPct)).ToList(),
            det.MonteCarlo.Advice.Select(a => new AdviceDto(a.Code, a.TitleFr, a.TitleEn, a.ExplanationFr, a.ExplanationEn, a.RecommendedPressing, a.RecommendedBlockHeight, a.RecommendedTempo, a.RecommendedFormation)).ToList(),
            det.MonteCarlo.DisclaimerFr, det.MonteCarlo.DisclaimerEn);

        return new SimulationDto(det.Match.HomeGoals, det.Match.AwayGoals, det.Match.Possession, det.Match.Shots, det.HomeShotsOnTarget, det.AwayShots, det.AwayShotsOnTarget, det.Match.Chances, det.HomeXg, det.AwayXg, det.PassAccuracy, det.Match.Seed, det.MonteCarlo.DisclaimerFr,
            det.Match.Events.Select(e => new MatchEventDto(e.Minute, e.Team, e.Type, e.Description, e.PitchX, e.PitchY)).ToList(), mc);
    }

    public CoachingEvaluation EvaluateCoaching(CoachingDecision d)
    {
        var eval = coaching.Evaluate(d, simulator);
        var sc = CoachingAcademyEngine.Scenarios.FirstOrDefault(s => s.Id == d.ScenarioId);
        coachHistory.Insert(0, new CoachSessionRecord { ScenarioId = d.ScenarioId, ScenarioTitle = sc?.TitleFr ?? d.ScenarioId, Score = eval.CoachScore, DecisionsSummary = $"{d.Formation} · Press {d.Instructions.Pressing}%", BadgeEarned = eval.Badge });
        return eval;
    }

    public List<CoachSessionRecord> GetCoachHistory() => coachHistory.ToList();

    public CsvImportResult ImportCsvLocal(string csv)
    {
        var lines = csv.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length <= 1) return new(0, 1, [new(1, "", "CSV vide.")], false);
        var added = 0;
        var errors = new List<CsvImportRowError>();
        for (var i = 1; i < lines.Length; i++)
        {
            var cols = lines[i].Split([',', ';']).Select(c => c.Trim().Trim('"')).ToArray();
            if (cols.Length < 8 || !DateOnly.TryParse(cols[2], CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob) || !int.TryParse(cols[4], out var h) || !decimal.TryParse(cols[5], CultureInfo.InvariantCulture, out var w))
            {
                errors.Add(new(i + 1, lines[i], "Ligne invalide."));
                continue;
            }
            Enum.TryParse<PlayerPosition>(cols[6], true, out var pos);
            var (created, err) = CreatePlayer(new CreatePlayerRequest(cols[0], cols[1], dob, cols[3], h, w, pos, null, cols[7]));
            if (created is not null) added++; else errors.Add(new(i + 1, cols[0], err ?? "Erreur"));
        }
        return new(added, errors.Count, errors, errors.Count == 0);
    }

    private PlayerDetailDto BuildDetail(Player player)
    {
        var score = calculator.Calculate(player);
        var pulse = insights.GetPulse(player);
        var p = score.Pillars ?? new StarPillars(75, 75, 75, 75, 75);
        var latest = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation { PlayerId = player.Id };
        return new PlayerDetailDto(
            ToCard(player),
            new ScoreDto(score.BaseScore, score.AgeFactor, score.PotentialScore, score.Uncertainty, score.Confidence.ToString(), score.Category.ToString(), score.Archetype, score.ArchetypeRule, score.DnaCode, new StarPillarsDto(p.Technique, p.Physical, p.Mental, p.Tactical, p.Consistency), score.Breakdown.Select(x => new BreakdownDto(x.Criterion, x.Weight, x.Value, x.Contribution)).ToList(), score.Strengths, score.Weaknesses),
            pulse, insights.GetPulseLabel(pulse),
            player.Evaluations.OrderBy(x => x.Date).Select((x, i) => new HistoryPointDto($"Éval. {i + 1}", Math.Round(calculator.Calculate(WithOnly(player, x)).PotentialScore, 1), x.Date.ToString("dd/MM"))).ToList(),
            insights.GetProjections(player).Select(x => new ProjectionPointDto(x.Horizon, x.Expected, x.LowerBound, x.UpperBound)).ToList(),
            insights.FindSimilarPlayers(player, players, false, 3).Select(s => new SimilarPlayerDto(s.Player.Id, s.Player.FullName, PosFr(s.Player.PrimaryPosition), s.Player.Club, s.Score, s.SimilarityPct, ToAvatarDto(s.Player.Avatar))).ToList(),
            insights.GetTrainingPlan(player).Select(d => new TrainingDrillDto(d.Criterion, d.TitleFr, d.TitleEn, d.DescriptionFr, d.DescriptionEn, d.CurrentValue, d.PotentialGain, d.Priority)).ToList(),
            player.Careers.OrderByDescending(c => c.StartDate).Select(c => new CareerEntryDto(c.Id, c.ClubName, c.Country, c.StartDate, c.EndDate, c.ArrivalType.ToString(), c.TransferFeeEur, c.Notes)).ToList(),
            player.Injuries.OrderByDescending(i => i.StartDate).Select(i => new InjuryDto(i.Id, i.Type, i.Severity.ToString(), i.StartDate, i.EndDate, i.DurationDays, i.Notes)).ToList(),
            player.Awards.OrderByDescending(a => a.Date).Select(a => new AwardDto(a.Id, a.Season, a.Title, a.Level.ToString(), a.Date)).ToList(),
            EnrichObs(observations.Where(o => o.PlayerId == player.Id).ToList()),
            new EvaluationDetailDto(latest.Id, latest.Date, latest.EvaluatorName, latest.Speed, latest.Endurance, latest.Technique, latest.Dribbling, latest.Passing, latest.Shooting, latest.Vision, latest.Tactics, latest.Discipline, latest.Consistency, latest.Reflexes, latest.Positioning, latest.Distribution, latest.Saves, latest.Handling, latest.Comment));
    }

    private PlayerCardDto ToCard(Player player)
    {
        var score = calculator.Calculate(player);
        var pulse = insights.GetPulse(player) ?? 0.9;
        var hidden = insights.GetHiddenValue(player);
        var fifa = insights.ComputeFifaStats(player);
        var pillars = score.Pillars ?? new StarPillars(75, 75, 75, 75, 75);
        var initials = string.Concat(player.FirstName.FirstOrDefault(), player.LastName.FirstOrDefault()).ToUpperInvariant();
        return new PlayerCardDto(player.Id, player.FullName, initials, player.Age, player.Nationality, player.Club, PosFr(player.PrimaryPosition), player.PrimaryPosition, player.SecondaryPosition, player.Status.ToString(), score.PotentialScore, score.BaseScore, pulse, score.Category.ToString(), score.Archetype, score.DnaCode, player.Evaluations.Count, player.Performances.Sum(x => x.Matches), player.Performances.Sum(x => x.Goals), player.Performances.Sum(x => x.Assists), player.Performances.Count > 0 ? Math.Round(player.Performances.Average(x => x.MatchRating), 1) : 7.0, score.PotentialScore >= 90 ? "gold" : score.PotentialScore >= 80 ? "cyan" : "violet", player.PreferredFoot, player.HeightCm, player.WeightKg, player.MarketValueEur, player.BirthDate, player.ContractEndDate, hidden.Tag, hidden.Delta, ToAvatarDto(player.Avatar), new StarPillarsDto(pillars.Technique, pillars.Physical, pillars.Mental, pillars.Tactical, pillars.Consistency), new FifaStatsDto(fifa.Pace, fifa.Shooting, fifa.Passing, fifa.Dribbling, fifa.Defending, fifa.Physical, fifa.IsGoalkeeper), player.IsDeleted);
    }

    private static List<ScoutObservationDto> EnrichObs(List<ScoutObservation> list)
    {
        var grp = list.GroupBy(x => x.PlayerId).ToDictionary(g => g.Key, g => g.Select(x => x.OverallNote).ToList());
        return list.Select(o =>
        {
            double? sd = null;
            bool alert = false;
            if (grp.TryGetValue(o.PlayerId, out var notes) && notes.Count >= 2)
            {
                var avg = notes.Average();
                sd = Math.Round(Math.Sqrt(notes.Average(n => Math.Pow(n - avg, 2))), 2);
                alert = sd >= 0.8;
            }
            return new ScoutObservationDto(o.Id, o.PlayerId, o.PlayerName, o.ScoutName, o.ScoutWeight, o.Date, o.Context.ToString(), o.OverallNote, o.TechnicalNote, o.PhysicalNote, o.TacticalNote, o.MentalNote, o.Comment, o.Location, alert, sd);
        }).ToList();
    }

    private static AvatarDto ToAvatarDto(AvatarProfile a) => new(a.SkinTone, a.HairStyle, a.HairColor, a.FacialHair, a.JerseyPrimary, a.JerseySecondary, a.JerseyPattern, a.ShirtNumber, a.Expression, a.Accessory);
    private static AvatarProfile ToAvatarModel(AvatarDto a) => new() { SkinTone = a.SkinTone, HairStyle = a.HairStyle, HairColor = a.HairColor, FacialHair = a.FacialHair, JerseyPrimary = a.JerseyPrimary, JerseySecondary = a.JerseySecondary, JerseyPattern = a.JerseyPattern, ShirtNumber = a.ShirtNumber, Expression = a.Expression, Accessory = a.Accessory };
    private static Player WithOnly(Player p, Evaluation e) { var c = new Player { Id = p.Id, FirstName = p.FirstName, LastName = p.LastName, BirthDate = p.BirthDate, PrimaryPosition = p.PrimaryPosition }; c.Evaluations.Add(e); return c; }
    private static string PosFr(PlayerPosition p) => p switch { PlayerPosition.Goalkeeper => "Gardien", PlayerPosition.CentreBack => "Défenseur central", PlayerPosition.FullBack => "Latéral", PlayerPosition.DefensiveMidfielder => "Milieu défensif", PlayerPosition.CentralMidfielder => "Relayeur", PlayerPosition.Winger => "Ailier", _ => "Avant-centre" };

    private static List<Player> SeedPlayers()
    {
        var specs = new (string First, string Last, string Nat, string Club, PlayerPosition Pos, PlayerPosition? Sec, int Year, int H, decimal W, int Num, double Lvl, double Step, PlayerStatus St, string Skin, string Hair, string HCol, string K1, string K2, string Pat, string Fac, string Acc, int G, int A, double R)[]
        {
            ("Aminata", "Diallo", "Sénégal", "AS Dakar", PlayerPosition.Winger, PlayerPosition.Striker, 2004, 171, 61, 11, 88, 1.9, PlayerStatus.Active, "#5A321D", "Braids", "#141214", "#0B1F3A", "#E5B95C", "Constellation", "None", "Headband", 16, 12, 8.2),
            ("Léo", "Martin", "France", "Lyon Academy", PlayerPosition.CentralMidfielder, PlayerPosition.DefensiveMidfielder, 2005, 178, 71, 8, 83, 1.4, PlayerStatus.Active, "#F5D0B5", "Undercut", "#4A3122", "#102E4D", "#2DD4BF", "Stripes", "Stubble", "CaptainBand", 7, 14, 7.9),
            ("Nora", "Benali", "Maroc", "Racing Club", PlayerPosition.CentreBack, PlayerPosition.DefensiveMidfielder, 2003, 176, 66, 4, 80, -0.4, PlayerStatus.Injured, "#D59B6E", "Ponytail", "#1E1A18", "#7F1D1D", "#F59E0B", "Sash", "None", "None", 3, 2, 7.5),
            ("Moussa", "Traoré", "Mali", "Bamako FC", PlayerPosition.Striker, PlayerPosition.Winger, 2002, 184, 79, 9, 82, 0.9, PlayerStatus.Active, "#3F2214", "Fade", "#141214", "#134E4A", "#E5B95C", "Chevron", "Goatee", "None", 21, 5, 7.8),
            ("Inès", "Robert", "France", "Montpellier", PlayerPosition.Goalkeeper, null, 2004, 181, 70, 1, 84, 1.1, PlayerStatus.Active, "#E8B892", "Bun", "#8C5A2B", "#E5B95C", "#0B1F3A", "Constellation", "None", "Gloves", 0, 1, 7.9),
            ("Chloé", "Moreau", "France", "Bordeaux", PlayerPosition.FullBack, PlayerPosition.Winger, 2006, 169, 60, 3, 76, 2.2, PlayerStatus.Active, "#F5D0B5", "Ponytail", "#C99A4E", "#1E3A8A", "#38BDF8", "Chevron", "None", "SportTape", 3, 9, 7.6),
            ("Samuel", "Eto'o Jr", "Cameroun", "Yaoundé Stars", PlayerPosition.Striker, PlayerPosition.Winger, 2005, 180, 74, 19, 81, -1.1, PlayerStatus.Active, "#5A321D", "Dreadlocks", "#141214", "#14532D", "#FACC15", "Stripes", "None", "None", 14, 4, 7.3),
            ("Youssef", "El-Amrani", "Maroc", "Casablanca Lab", PlayerPosition.DefensiveMidfielder, PlayerPosition.CentralMidfielder, 2004, 182, 76, 6, 79, 1.7, PlayerStatus.Active, "#BD7E52", "Curly", "#141214", "#0B1F3A", "#1B7F9E", "Halves", "ShortBeard", "None", 4, 8, 8.1),
            ("Lucas", "Silva", "Brésil", "Santos Futuro", PlayerPosition.Winger, PlayerPosition.CentralMidfielder, 2006, 174, 67, 7, 85, 2.5, PlayerStatus.Active, "#BD7E52", "Curly", "#2B1E17", "#1D4ED8", "#FACC15", "Sash", "None", "Headband", 13, 15, 8.3),
            ("Kofi", "Mensah", "Ghana", "Accra Elite", PlayerPosition.CentreBack, PlayerPosition.FullBack, 2003, 188, 83, 5, 81, 0.8, PlayerStatus.Active, "#3F2214", "Buzz", "#141214", "#1E293B", "#38BDF8", "Solid", "FullBeard", "None", 2, 1, 7.6),
            ("Elena", "Vargas", "Espagne", "Valence Juvenil", PlayerPosition.CentralMidfielder, PlayerPosition.Winger, 2005, 168, 59, 10, 84, 1.5, PlayerStatus.Active, "#E8B892", "Wavy", "#2B1E17", "#312E81", "#F59E0B", "Constellation", "None", "CaptainBand", 9, 13, 8.0),
            ("Théo", "Dupont", "Belgique", "Bruges Academy", PlayerPosition.FullBack, PlayerPosition.DefensiveMidfielder, 2004, 179, 73, 2, 78, 0.9, PlayerStatus.Active, "#F5D0B5", "Slicked", "#8C5A2B", "#0F172A", "#22D3EE", "Stripes", "Stubble", "None", 2, 7, 7.4),
            ("Haruto", "Tanaka", "Japon", "Tokyo Next", PlayerPosition.DefensiveMidfielder, PlayerPosition.CentralMidfielder, 2005, 175, 69, 14, 80, 1.6, PlayerStatus.Loaned, "#F5D0B5", "Slicked", "#141214", "#1E3A8A", "#F43F5E", "Chevron", "None", "None", 3, 10, 7.9),
            ("Mateo", "Gómez", "Colombie", "Medellín Pro", PlayerPosition.CentreBack, PlayerPosition.FullBack, 2004, 185, 79, 15, 77, 1.2, PlayerStatus.Active, "#9A5E3B", "Fade", "#141214", "#064E3B", "#34D399", "Solid", "Stubble", "None", 2, 2, 7.4),
            ("Amadou", "Ndiaye", "Sénégal", "Saint-Louis FC", PlayerPosition.Goalkeeper, null, 2003, 191, 84, 16, 79, 0.7, PlayerStatus.Active, "#3F2214", "Locs", "#141214", "#0D9488", "#E5B95C", "Halves", "Goatee", "Gloves", 0, 0, 7.5)
        };

        var list = new List<Player>();
        for (var i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            var p = new Player
            {
                FirstName = s.First, LastName = s.Last, Nationality = s.Nat, Club = s.Club,
                PrimaryPosition = s.Pos, SecondaryPosition = s.Sec, BirthDate = new DateOnly(s.Year, (i % 11) + 1, 12),
                HeightCm = s.H, WeightKg = s.W, ShirtNumber = s.Num, Status = s.St, PreferredFoot = i % 3 == 0 ? "Gauche" : "Droit",
                MarketValueEur = (decimal)(s.Lvl * 18_000), ContractEndDate = i == 3 ? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(58)) : DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(18)),
                Avatar = new AvatarProfile { SkinTone = s.Skin, HairStyle = s.Hair, HairColor = s.HCol, FacialHair = s.Fac, JerseyPrimary = s.K1, JerseySecondary = s.K2, JerseyPattern = s.Pat, ShirtNumber = s.Num, Expression = "Confident", Accessory = s.Acc }
            };
            for (var e = 0; e < 4; e++)
            {
                var lvl = Math.Clamp(s.Lvl + (e - 3) * s.Step, 52, 96);
                var gk = s.Pos == PlayerPosition.Goalkeeper;
                p.Evaluations.Add(new Evaluation { PlayerId = p.Id, Date = DateTime.UtcNow.AddDays(-(3 - e) * 24), Speed = Math.Clamp(s.Pos == PlayerPosition.Winger ? lvl + 5 : lvl - 4, 48, 98), Endurance = Math.Clamp(lvl, 50, 96), Technique = Math.Clamp(lvl + 1, 50, 96), Dribbling = Math.Clamp(s.Pos == PlayerPosition.Winger ? lvl + 4 : lvl - 3, 45, 97), Passing = Math.Clamp(s.Pos == PlayerPosition.CentralMidfielder ? lvl + 5 : lvl - 2, 48, 96), Shooting = Math.Clamp(s.Pos == PlayerPosition.Striker ? lvl + 6 : lvl - 8, 42, 97), Vision = Math.Clamp(lvl - 1, 48, 96), Tactics = Math.Clamp(s.Pos == PlayerPosition.CentreBack ? lvl + 5 : lvl - 2, 50, 96), Discipline = Math.Clamp(lvl, 55, 95), Consistency = Math.Clamp(lvl, 55, 95), Reflexes = gk ? Math.Clamp(lvl + 5, 60, 97) : 18, Positioning = gk ? Math.Clamp(lvl + 3, 60, 96) : 18, Distribution = gk ? Math.Clamp(lvl - 1, 55, 94) : 18, Saves = gk ? Math.Clamp(lvl + 4, 60, 96) : 18, Handling = gk ? Math.Clamp(lvl, 55, 94) : 18, Comment = "Suivi NextStar." });
            }
            p.Performances.Add(new Performance { PlayerId = p.Id, Club = p.Club, Matches = 18 + i, Minutes = 1400, Goals = s.G, Assists = s.A, MatchRating = s.R });
            p.Careers.Add(new CareerEntry { PlayerId = p.Id, ClubName = p.Club, Country = p.Nationality, StartDate = new DateOnly(2023, 7, 1), ArrivalType = ArrivalType.Academy, Notes = "Titulaire académie." });
            if (s.St == PlayerStatus.Injured) p.Injuries.Add(new InjuryRecord { PlayerId = p.Id, Type = "Entorse cheville droite", Severity = InjurySeverity.Moderate, StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-36)), Notes = "Réathlétisation." });
            if (s.Lvl >= 82) p.Awards.Add(new AwardRecord { PlayerId = p.Id, Season = "2024-2025", Title = "Équipe-Type NextStar", Level = AwardLevel.Individual, Date = new DateOnly(2025, 6, 15) });
            list.Add(p);
        }
        return list;
    }

    private void SeedAux()
    {
        observations.Add(new ScoutObservation { PlayerId = players[0].Id, PlayerName = players[0].FullName, ScoutName = "Debora Queen", ScoutWeight = 1.2, Context = ScoutContext.Match, OverallNote = 9.1, TechnicalNote = 9.0, PhysicalNote = 9.4, TacticalNote = 8.2, MentalNote = 8.8, Comment = "Accélérations dévastatrices sur le couloir gauche.", Location = "Dakar" });
        observations.Add(new ScoutObservation { PlayerId = players[0].Id, PlayerName = players[0].FullName, ScoutName = "Marc Lefèvre", ScoutWeight = 0.9, Context = ScoutContext.Match, OverallNote = 7.4, TechnicalNote = 8.2, PhysicalNote = 8.8, TacticalNote = 6.5, MentalNote = 7.2, Comment = "Très explosive, repli défensif perfectible.", Location = "Dakar" });
        observations.Add(new ScoutObservation { PlayerId = players[1].Id, PlayerName = players[1].FullName, ScoutName = "Debora Queen", ScoutWeight = 1.2, Context = ScoutContext.Training, OverallNote = 8.6, TechnicalNote = 8.9, PhysicalNote = 8.1, TacticalNote = 8.8, MentalNote = 8.7, Comment = "Contrôle du tempo remarquable.", Location = "Lyon" });
        alerts.Add(new AlertItem { PlayerId = players[2].Id, PlayerName = players[2].FullName, Type = "INJURY_LONG", MessageFr = "Blessure active de plus de 30 jours.", MessageEn = "Active injury exceeding 30 days.", Severity = AlertSeverity.Urgent });
        alerts.Add(new AlertItem { PlayerId = players[3].Id, PlayerName = players[3].FullName, Type = "CONTRACT_EXPIRY", MessageFr = "Fin de contrat dans moins de 90 jours.", MessageEn = "Contract expiring within 90 days.", Severity = AlertSeverity.Urgent });
        alerts.Add(new AlertItem { PlayerId = players[6].Id, PlayerName = players[6].FullName, Type = "PULSE_DROP", MessageFr = "Pulse en baisse sur 3 évaluations.", MessageEn = "Declining Pulse across 3 evaluations.", Severity = AlertSeverity.Warning });
        audits.Add(new AuditLogEntry { Action = "INIT", EntityType = "Workspace", EntityId = "LOCAL", Summary = "Mode autonome PWA initialisé avec 15 profils." });
    }
}
