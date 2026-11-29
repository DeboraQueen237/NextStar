using Microsoft.EntityFrameworkCore;
using NextStar.Application.Scoring;
using NextStar.Application.Validation;
using NextStar.Domain;
using NextStar.Infrastructure.Persistence;
using NextStar.Shared;

namespace NextStar.Api;

public sealed class PlayerStore
{
    private readonly IDbContextFactory<NextStarDbContext> dbFactory;
    private readonly StarScoreCalculator calculator;
    private readonly PlayerInsightsService insights;

    public PlayerStore(IDbContextFactory<NextStarDbContext> dbFactory, StarScoreCalculator calculator, PlayerInsightsService insights)
    {
        this.dbFactory = dbFactory;
        this.calculator = calculator;
        this.insights = insights;
        EnsureSeeded();
    }

    private void EnsureSeeded()
    {
        using var db = dbFactory.CreateDbContext();
        db.Database.EnsureCreated();

        // Load persisted custom weight profiles into calculator
        var savedWeights = db.WeightProfiles.ToList();
        foreach (var grp in savedWeights.GroupBy(x => x.Position))
        {
            var dict = grp.ToDictionary(x => x.Criterion, x => x.Weight);
            calculator.TrySetWeights(grp.Key, dict, out _);
        }

        if (!db.Users.Any())
        {
            db.Users.AddRange(
                new AppUser { Email = "admin@nextstar.app", DisplayName = "Debora Queen", Role = UserRole.Admin, PasswordHash = BCrypt.Net.BCrypt.HashPassword("NextStar2026!"), Language = "fr", Theme = "dark" },
                new AppUser { Email = "scout@nextstar.app", DisplayName = "Kévin Mbappé-Scout", Role = UserRole.Recruiter, PasswordHash = BCrypt.Net.BCrypt.HashPassword("NextStar2026!"), Language = "fr", Theme = "dark" },
                new AppUser { Email = "coach@nextstar.app", DisplayName = "Sébastien Girard", Role = UserRole.Coach, PasswordHash = BCrypt.Net.BCrypt.HashPassword("NextStar2026!"), Language = "fr", Theme = "dark" },
                new AppUser { Email = "viewer@nextstar.app", DisplayName = "Clara Invitée", Role = UserRole.ReadOnly, PasswordHash = BCrypt.Net.BCrypt.HashPassword("NextStar2026!"), Language = "en", Theme = "light" });
            db.SaveChanges();
        }

        if (db.Players.Any()) return;

        var seeded = BuildSeedPlayers();
        db.Players.AddRange(seeded);

        var observations = new List<ScoutObservation>
        {
            new() { PlayerId = seeded[0].Id, PlayerName = seeded[0].FullName, ScoutName = "Debora Queen", ScoutWeight = 1.2, Context = ScoutContext.Match, OverallNote = 9.1, TechnicalNote = 9.0, PhysicalNote = 9.4, TacticalNote = 8.2, MentalNote = 8.8, Comment = "Accélérations dévastatrices sur le couloir gauche, décisive sur deux buts.", Location = "Dakar · Stade Abdoulaye Wade", Date = DateTime.UtcNow.AddHours(-3) },
            new() { PlayerId = seeded[0].Id, PlayerName = seeded[0].FullName, ScoutName = "Marc Lefèvre", ScoutWeight = 0.9, Context = ScoutContext.Match, OverallNote = 7.4, TechnicalNote = 8.2, PhysicalNote = 8.8, TacticalNote = 6.5, MentalNote = 7.2, Comment = "Très explosive mais repli défensif parfois tardif en seconde mi-temps.", Location = "Dakar · Stade Abdoulaye Wade", Date = DateTime.UtcNow.AddDays(-1) },
            new() { PlayerId = seeded[1].Id, PlayerName = seeded[1].FullName, ScoutName = "Debora Queen", ScoutWeight = 1.2, Context = ScoutContext.Training, OverallNote = 8.6, TechnicalNote = 8.9, PhysicalNote = 8.1, TacticalNote = 8.8, MentalNote = 8.7, Comment = "Contrôle du tempo remarquable, casse deux lignes à chaque prise de balle.", Location = "Lyon · Groupama Academy", Date = DateTime.UtcNow.AddDays(-1) },
            new() { PlayerId = seeded[5].Id, PlayerName = seeded[5].FullName, ScoutName = "Amina Sow", ScoutWeight = 1.0, Context = ScoutContext.Tournament, OverallNote = 8.3, TechnicalNote = 8.0, PhysicalNote = 8.7, TacticalNote = 8.1, MentalNote = 8.5, Comment = "Volume de courses impressionnant et centres précis du pied gauche.", Location = "Bordeaux · Tournoi U20", Date = DateTime.UtcNow.AddDays(-2) },
            new() { PlayerId = seeded[4].Id, PlayerName = seeded[4].FullName, ScoutName = "Sébastien Girard", ScoutWeight = 1.1, Context = ScoutContext.Match, OverallNote = 8.8, TechnicalNote = 8.5, PhysicalNote = 8.6, TacticalNote = 9.0, MentalNote = 9.1, Comment = "Autorité dans les airs et trois arrêts réflexes décisifs.", Location = "Montpellier · Grammont", Date = DateTime.UtcNow.AddDays(-4) }
        };
        db.ScoutObservations.AddRange(observations);

        db.Alerts.AddRange(
            new AlertItem { PlayerId = seeded[2].Id, PlayerName = seeded[2].FullName, Type = "INJURY_LONG", MessageFr = "Blessure active de plus de 30 jours (entorse cheville).", MessageEn = "Active injury exceeding 30 days (ankle sprain).", Severity = AlertSeverity.Urgent },
            new AlertItem { PlayerId = seeded[3].Id, PlayerName = seeded[3].FullName, Type = "CONTRACT_EXPIRY", MessageFr = "Fin de contrat dans moins de 90 jours — renouvellement prioritaire.", MessageEn = "Contract expiring within 90 days — priority renewal.", Severity = AlertSeverity.Urgent },
            new AlertItem { PlayerId = seeded[6].Id, PlayerName = seeded[6].FullName, Type = "PULSE_DROP", MessageFr = "Pulse en baisse sur les 3 dernières évaluations (-1.1 pts/éval).", MessageEn = "Declining Pulse across the last 3 evaluations (-1.1 pts/eval).", Severity = AlertSeverity.Warning },
            new AlertItem { PlayerId = seeded[0].Id, PlayerName = seeded[0].FullName, Type = "SCOUT_DIVERGENCE", MessageFr = "Écart-type élevé entre deux observateurs (1.7 pts) — double lecture conseillée.", MessageEn = "High standard deviation between two scouts (1.7 pts) — second review advised.", Severity = AlertSeverity.Info },
            new AlertItem { PlayerId = seeded[7].Id, PlayerName = seeded[7].FullName, Type = "HIDDEN_GEM", MessageFr = "Valeur cachée détectée : rendement match nettement supérieur au StarScore.", MessageEn = "Hidden value detected: match output significantly exceeds StarScore.", Severity = AlertSeverity.Info });

        db.AuditLogs.Add(new AuditLogEntry
        {
            UserName = "Système NextStar",
            Role = "Admin",
            Action = "SEED",
            EntityType = "Database",
            EntityId = "INIT",
            Summary = $"Initialisation SQLite avec {seeded.Count} profils complets, évaluations historiques et observations."
        });

        db.SaveChanges();
    }

    private IQueryable<Player> QueryPlayers(NextStarDbContext db, bool includeDeleted = false) =>
        db.Players
            .Include(x => x.Evaluations)
            .Include(x => x.Performances)
            .Include(x => x.Careers)
            .Include(x => x.Injuries)
            .Include(x => x.Awards)
            .Include(x => x.ScoutObservations)
            .Where(x => includeDeleted || !x.IsDeleted);

    public Player? Find(Guid id, bool includeDeleted = false)
    {
        using var db = dbFactory.CreateDbContext();
        return QueryPlayers(db, includeDeleted).FirstOrDefault(x => x.Id == id);
    }

    public IReadOnlyList<PlayerCardDto> Search(string? query, string? position = null, string? status = null, bool includeDeleted = false)
    {
        using var db = dbFactory.CreateDbContext();
        var list = QueryPlayers(db, includeDeleted).ToList();
        var cards = list.Select(ToCard).ToList();

        if (!string.IsNullOrWhiteSpace(query))
        {
            cards = cards.Where(x =>
                x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Club.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Nationality.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Position.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.DnaCode.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Archetype.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(position))
        {
            cards = cards.Where(x => x.Position.Equals(position, StringComparison.OrdinalIgnoreCase) || x.PositionEnum.ToString().Equals(position, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            cards = cards.Where(x => x.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return cards.OrderByDescending(x => x.Score).ToList();
    }

    public DashboardDto Dashboard()
    {
        using var db = dbFactory.CreateDbContext();
        var active = QueryPlayers(db).ToList();
        var cards = active.Select(ToCard).OrderByDescending(x => x.Score).ToList();
        var alerts = db.Alerts.OrderByDescending(a => a.CreatedAt).ToList();
        var unreadAlerts = alerts.Where(a => !a.IsRead).ToList();
        var urgentCount = unreadAlerts.Count(a => a.Severity == AlertSeverity.Urgent);
        var scoutCount = db.ScoutObservations.Select(o => o.ScoutName).Distinct().Count() + 18;
        var hiddenGems = cards.Where(c => c.HiddenValueTag == "Sous-exploité").Take(4).ToList();
        if (hiddenGems.Count < 3) hiddenGems = cards.OrderByDescending(c => c.Trend).Take(3).ToList();

        var avgScore = Math.Round(cards.DefaultIfEmpty().Average(x => x?.Score ?? 0), 1);
        var risingCount = cards.Count(c => c.Trend > 0.5);
        var droppingCount = cards.Count(c => c.Trend < -0.5);

        return new DashboardDto(
            active.Count,
            scoutCount,
            avgScore,
            unreadAlerts.Count,
            urgentCount,
            cards.Take(4).ToList(),
            [
                new("Pulse académie", "Academy Pulse", $"+{Math.Round(cards.Average(c => Math.Max(0, c.Trend)), 1):0.0}%", $"{risingCount} profils en progression constante sur 6 semaines", $"{risingCount} profiles steadily trending up over 6 weeks", "positive"),
                new("Points de vigilance", "Watchlist Alerts", $"{Math.Max(droppingCount, urgentCount)} profils", "Baisse de Pulse, blessures longues ou fins de contrat", "Pulse dips, extended injuries, or expiring contracts", "warning"),
                new("Valeur cachée", "Hidden Value", $"{cards.Count(c => c.HiddenValueTag == "Sous-exploité")} pépites", "Rendement match supérieur à la note d'évaluation", "Match performance exceeds current evaluation rating", "info")
            ],
            [72.4, 74.1, 75.8, 76.2, 78.9, 80.4, avgScore],
            alerts.Take(8).Select(ToAlertDto).ToList(),
            hiddenGems);
    }

    public PlayerDetailDto? DetailById(Guid id)
    {
        using var db = dbFactory.CreateDbContext();
        var all = QueryPlayers(db).ToList();
        var player = all.FirstOrDefault(x => x.Id == id);
        return player is null ? null : BuildDetail(player, all);
    }

    public IReadOnlyList<DuplicateMatchDto> CheckDuplicates(string firstName, string lastName, DateOnly birthDate)
    {
        using var db = dbFactory.CreateDbContext();
        var all = db.Players.Where(x => !x.IsDeleted).ToList();
        return insights.FindFuzzyDuplicates(firstName, lastName, birthDate, all)
            .Select(m => new DuplicateMatchDto(m.Candidate.Id, m.Candidate.FullName, m.Candidate.Club, m.Candidate.BirthDate, m.SimilarityPct))
            .ToList();
    }

    public (PlayerCardDto? Player, Dictionary<string, string[]>? Errors, bool IsValid) Create(CreatePlayerRequest request, string actor = "Debora Queen")
    {
        var avatar = request.Avatar is not null
            ? ToAvatarModel(request.Avatar)
            : AvatarProfile.FromSeed(Guid.NewGuid(), request.PrimaryPosition, request.ShirtNumber, request.Nationality);

        var player = new Player
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            BirthDate = request.BirthDate,
            Nationality = string.IsNullOrWhiteSpace(request.Nationality) ? "France" : request.Nationality.Trim(),
            HeightCm = request.HeightCm,
            WeightKg = request.WeightKg,
            PrimaryPosition = request.PrimaryPosition,
            SecondaryPosition = request.SecondaryPosition,
            Club = string.IsNullOrWhiteSpace(request.Club) ? "Académie NextStar" : request.Club.Trim(),
            PreferredFoot = request.PreferredFoot,
            ShirtNumber = request.ShirtNumber > 0 ? request.ShirtNumber : avatar.ShirtNumber,
            MarketValueEur = request.MarketValueEur > 0 ? request.MarketValueEur : 150_000m,
            ContractEndDate = request.ContractEndDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2)),
            Avatar = avatar
        };

        var validation = new PlayerValidator().Validate(player);
        if (!validation.IsValid)
        {
            var err = validation.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(x => x.ErrorMessage).ToArray());
            return (null, err, false);
        }

        player.Evaluations.Add(DefaultEvaluation(player.Id, request.PrimaryPosition));
        player.Performances.Add(new Performance { PlayerId = player.Id, Club = player.Club, Season = "2025-2026", Matches = 12, Minutes = 960, Goals = request.PrimaryPosition is PlayerPosition.Striker or PlayerPosition.Winger ? 5 : 1, Assists = 3, MatchRating = 7.1 });
        player.Careers.Add(new CareerEntry { PlayerId = player.Id, ClubName = player.Club, Country = player.Nationality, StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-8)), ArrivalType = ArrivalType.Academy, Notes = "Intégration au suivi NextStar." });

        var score = calculator.Calculate(player);
        player.Archetype = score.Archetype;
        player.DnaCode = score.DnaCode;

        using var db = dbFactory.CreateDbContext();
        db.Players.Add(player);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "CREATE", EntityType = "Player", EntityId = player.Id.ToString(), Summary = $"Création du profil {player.FullName} ({player.Club})." });
        db.SaveChanges();

        return (ToCard(player), null, true);
    }

    public (PlayerDetailDto? Detail, Dictionary<string, string[]>? Errors, bool IsValid) Update(Guid id, UpdatePlayerRequest request, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (player is null) return (null, new() { ["id"] = ["Joueur introuvable."] }, false);

        player.FirstName = request.FirstName.Trim();
        player.LastName = request.LastName.Trim();
        player.BirthDate = request.BirthDate;
        player.Nationality = request.Nationality.Trim();
        player.HeightCm = request.HeightCm;
        player.WeightKg = request.WeightKg;
        player.PrimaryPosition = request.PrimaryPosition;
        player.SecondaryPosition = request.SecondaryPosition;
        player.Club = request.Club.Trim();
        player.Status = request.Status;
        player.PreferredFoot = request.PreferredFoot;
        player.ShirtNumber = request.ShirtNumber;
        player.MarketValueEur = request.MarketValueEur;
        player.ContractEndDate = request.ContractEndDate;
        if (request.Avatar is not null) player.Avatar = ToAvatarModel(request.Avatar);
        player.UpdatedAt = DateTime.UtcNow;

        var validation = new PlayerValidator().Validate(player);
        if (!validation.IsValid)
        {
            var err = validation.Errors.GroupBy(e => e.PropertyName).ToDictionary(g => g.Key, g => g.Select(x => x.ErrorMessage).ToArray());
            return (null, err, false);
        }

        var score = calculator.Calculate(player);
        player.Archetype = score.Archetype;
        player.DnaCode = score.DnaCode;

        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "UPDATE", EntityType = "Player", EntityId = player.Id.ToString(), Summary = $"Mise à jour du profil et de l'avatar de {player.FullName}." });
        db.SaveChanges();

        var all = QueryPlayers(db).ToList();
        return (BuildDetail(player, all), null, true);
    }

    public PlayerDetailDto? AddEvaluation(Guid id, CreateEvaluationRequest request, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (player is null) return null;

        var eval = new Evaluation
        {
            PlayerId = id,
            EvaluatorName = string.IsNullOrWhiteSpace(request.EvaluatorName) ? actor : request.EvaluatorName,
            Speed = Math.Clamp(request.Speed, 0, 100),
            Endurance = Math.Clamp(request.Endurance, 0, 100),
            Technique = Math.Clamp(request.Technique, 0, 100),
            Dribbling = Math.Clamp(request.Dribbling, 0, 100),
            Passing = Math.Clamp(request.Passing, 0, 100),
            Shooting = Math.Clamp(request.Shooting, 0, 100),
            Vision = Math.Clamp(request.Vision, 0, 100),
            Tactics = Math.Clamp(request.Tactics, 0, 100),
            Discipline = Math.Clamp(request.Discipline, 0, 100),
            Consistency = Math.Clamp(request.Consistency, 0, 100),
            Reflexes = Math.Clamp(request.Reflexes, 0, 100),
            Positioning = Math.Clamp(request.Positioning, 0, 100),
            Distribution = Math.Clamp(request.Distribution, 0, 100),
            Saves = Math.Clamp(request.Saves, 0, 100),
            Handling = Math.Clamp(request.Handling, 0, 100),
            Comment = request.Comment
        };

        db.Evaluations.Add(eval);
        player.Evaluations.Add(eval);
        player.UpdatedAt = DateTime.UtcNow;
        var score = calculator.Calculate(player);
        player.Archetype = score.Archetype;
        player.DnaCode = score.DnaCode;

        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Recruiter", Action = "EVALUATE", EntityType = "Evaluation", EntityId = eval.Id.ToString(), Summary = $"Nouvelle évaluation pour {player.FullName} -> StarScore {score.PotentialScore:0.0}." });
        db.SaveChanges();

        var all = QueryPlayers(db).ToList();
        return BuildDetail(player, all);
    }

    public (PlayerDetailDto? Detail, string? Error) AddCareer(Guid id, CreateCareerEntryRequest req, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (player is null) return (null, "Joueur introuvable.");

        var (ok, err) = CareerValidator.ValidateNoOverlap(player.Careers, req.StartDate, req.EndDate);
        if (!ok) return (null, err);

        var entry = new CareerEntry { PlayerId = id, ClubName = req.ClubName.Trim(), Country = req.Country.Trim(), StartDate = req.StartDate, EndDate = req.EndDate, ArrivalType = req.ArrivalType, TransferFeeEur = req.TransferFeeEur, Notes = req.Notes };
        db.Careers.Add(entry);
        player.Careers.Add(entry);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Coach", Action = "ADD_CAREER", EntityType = "Career", EntityId = entry.Id.ToString(), Summary = $"Étape carrière {entry.ClubName} ajoutée pour {player.FullName}." });
        db.SaveChanges();

        return (BuildDetail(player, QueryPlayers(db).ToList()), null);
    }

    public (PlayerDetailDto? Detail, string? Error) AddInjury(Guid id, CreateInjuryRequest req, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (player is null) return (null, "Joueur introuvable.");
        if (req.EndDate.HasValue && req.EndDate.Value < req.StartDate) return (null, "La date de fin doit être postérieure à la date de début.");

        var inj = new InjuryRecord { PlayerId = id, Type = req.Type.Trim(), Severity = req.Severity, StartDate = req.StartDate, EndDate = req.EndDate, Notes = req.Notes };
        db.Injuries.Add(inj);
        player.Injuries.Add(inj);
        if (!req.EndDate.HasValue) player.Status = PlayerStatus.Injured;
        if (inj.DurationDays >= 30)
        {
            db.Alerts.Add(new AlertItem { PlayerId = id, PlayerName = player.FullName, Type = "INJURY_LONG", MessageFr = $"Blessure longue enregistrée : {inj.Type} ({inj.DurationDays} jours).", MessageEn = $"Long injury logged: {inj.Type} ({inj.DurationDays} days).", Severity = AlertSeverity.Urgent });
        }
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Coach", Action = "ADD_INJURY", EntityType = "Injury", EntityId = inj.Id.ToString(), Summary = $"Blessure ({inj.Type}) enregistrée pour {player.FullName}." });
        db.SaveChanges();

        return (BuildDetail(player, QueryPlayers(db).ToList()), null);
    }

    public PlayerDetailDto? AddAward(Guid id, CreateAwardRequest req, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (player is null) return null;

        var award = new AwardRecord { PlayerId = id, Season = req.Season, Title = req.Title.Trim(), Level = req.Level, Date = req.Date };
        db.Awards.Add(award);
        player.Awards.Add(award);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Coach", Action = "ADD_AWARD", EntityType = "Award", EntityId = award.Id.ToString(), Summary = $"Trophée '{award.Title}' ajouté pour {player.FullName}." });
        db.SaveChanges();

        return BuildDetail(player, QueryPlayers(db).ToList());
    }

    public bool Archive(Guid id, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = db.Players.FirstOrDefault(x => x.Id == id && !x.IsDeleted);
        if (player is null) return false;
        player.IsDeleted = true;
        player.Status = PlayerStatus.Archived;
        player.UpdatedAt = DateTime.UtcNow;
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "ARCHIVE", EntityType = "Player", EntityId = id.ToString(), Summary = $"Archivage (corbeille) de {player.FullName}." });
        db.SaveChanges();
        return true;
    }

    public bool Restore(Guid id, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = db.Players.FirstOrDefault(x => x.Id == id && x.IsDeleted);
        if (player is null) return false;
        player.IsDeleted = false;
        player.Status = PlayerStatus.Active;
        player.UpdatedAt = DateTime.UtcNow;
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "RESTORE", EntityType = "Player", EntityId = id.ToString(), Summary = $"Restauration depuis la corbeille de {player.FullName}." });
        db.SaveChanges();
        return true;
    }

    public IReadOnlyList<ScoutObservationDto> GetObservations()
    {
        using var db = dbFactory.CreateDbContext();
        var list = db.ScoutObservations.OrderByDescending(x => x.Date).ToList();
        return EnrichObservations(list);
    }

    public ScoutObservationDto? AddObservation(CreateScoutObservationRequest req, string actor = "Debora Queen")
    {
        using var db = dbFactory.CreateDbContext();
        var player = db.Players.FirstOrDefault(x => x.Id == req.PlayerId && !x.IsDeleted);
        if (player is null) return null;

        var obs = new ScoutObservation
        {
            PlayerId = req.PlayerId,
            PlayerName = player.FullName,
            ScoutName = string.IsNullOrWhiteSpace(req.ScoutName) ? actor : req.ScoutName.Trim(),
            ScoutWeight = Math.Clamp(req.ScoutWeight, 0.5, 2.0),
            Context = req.Context,
            OverallNote = Math.Clamp(req.OverallNote, 1, 10),
            TechnicalNote = Math.Clamp(req.TechnicalNote, 1, 10),
            PhysicalNote = Math.Clamp(req.PhysicalNote, 1, 10),
            TacticalNote = Math.Clamp(req.TacticalNote, 1, 10),
            MentalNote = Math.Clamp(req.MentalNote, 1, 10),
            Comment = req.Comment.Trim(),
            Location = string.IsNullOrWhiteSpace(req.Location) ? "Terrain Académie" : req.Location.Trim()
        };

        db.ScoutObservations.Add(obs);
        db.AuditLogs.Add(new AuditLogEntry { UserName = obs.ScoutName, Role = "Recruiter", Action = "SCOUT_OBS", EntityType = "ScoutObservation", EntityId = obs.Id.ToString(), Summary = $"Observation terrain {obs.OverallNote:0.0}/10 pour {player.FullName}." });
        db.SaveChanges();

        var allForPlayer = db.ScoutObservations.Where(x => x.PlayerId == req.PlayerId).ToList();
        return EnrichObservations(allForPlayer).First(x => x.Id == obs.Id);
    }

    public IReadOnlyList<AlertDto> GetAlerts()
    {
        using var db = dbFactory.CreateDbContext();
        return db.Alerts.OrderByDescending(x => x.CreatedAt).ToList().Select(ToAlertDto).ToList();
    }

    public bool MarkAlertRead(Guid id)
    {
        using var db = dbFactory.CreateDbContext();
        var item = db.Alerts.FirstOrDefault(x => x.Id == id);
        if (item is null) return false;
        item.ReadAt = DateTime.UtcNow;
        db.SaveChanges();
        return true;
    }

    public void MarkAllAlertsRead()
    {
        using var db = dbFactory.CreateDbContext();
        foreach (var a in db.Alerts.Where(x => x.ReadAt == null)) a.ReadAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    public IReadOnlyList<WeightProfileDto> GetWeightProfiles() =>
        Enum.GetValues<PlayerPosition>()
            .Select(p => new WeightProfileDto(p, new Dictionary<string, double>(calculator.GetEffectiveWeights(p)), calculator.WeightsVersion))
            .ToList();

    public (bool Success, string Error) SaveWeightProfile(PlayerPosition position, Dictionary<string, double> weights, string actor = "Debora Queen")
    {
        if (!calculator.TrySetWeights(position, weights, out var err)) return (false, err);

        using var db = dbFactory.CreateDbContext();
        var old = db.WeightProfiles.Where(x => x.Position == position).ToList();
        db.WeightProfiles.RemoveRange(old);
        foreach (var kv in weights)
        {
            db.WeightProfiles.Add(new PositionWeightProfile { Position = position, Criterion = kv.Key, Weight = kv.Value, Version = calculator.WeightsVersion });
        }
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "WEIGHTS_UPDATE", EntityType = "WeightProfile", EntityId = position.ToString(), Summary = $"Mise à jour des pondérations {Position(position)} (v{calculator.WeightsVersion})." });
        db.SaveChanges();
        return (true, string.Empty);
    }

    public void ResetWeightProfiles(string actor = "Debora Queen")
    {
        calculator.ResetWeights();
        using var db = dbFactory.CreateDbContext();
        db.WeightProfiles.RemoveRange(db.WeightProfiles);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "WEIGHTS_RESET", EntityType = "WeightProfile", EntityId = "ALL", Summary = "Réinitialisation des pondérations par défaut." });
        db.SaveChanges();
    }

    public IReadOnlyList<AuditLogDto> GetAuditLogs(int limit = 50)
    {
        using var db = dbFactory.CreateDbContext();
        return db.AuditLogs.OrderByDescending(x => x.Timestamp).Take(limit)
            .Select(x => new AuditLogDto(x.Id, x.UserName, x.Role, x.Action, x.EntityType, x.EntityId, x.Summary, x.Timestamp))
            .ToList();
    }

    public void RecordCoachSession(CoachSessionRecord session)
    {
        using var db = dbFactory.CreateDbContext();
        db.CoachSessions.Add(session);
        db.AuditLogs.Add(new AuditLogEntry { UserName = session.UserName, Role = "Coach", Action = "COACH_SESSION", EntityType = "CoachSession", EntityId = session.Id.ToString(), Summary = $"Scénario {session.ScenarioTitle} terminé : {session.Score}/100 ({session.BadgeEarned})." });
        db.SaveChanges();
    }

    public IReadOnlyList<CoachSessionRecord> GetCoachHistory()
    {
        using var db = dbFactory.CreateDbContext();
        return db.CoachSessions.OrderByDescending(x => x.Date).Take(30).ToList();
    }

    public AppUser? Authenticate(string email, string password)
    {
        using var db = dbFactory.CreateDbContext();
        var user = db.Users.FirstOrDefault(u => u.Email.ToLower() == email.Trim().ToLower());
        if (user is null || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash)) return null;
        user.LastLoginAt = DateTime.UtcNow;
        db.SaveChanges();
        return user;
    }

    public async Task<string> BackupAsync(string dir, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var path = await db.CreateBackupAsync(dir, ct);
        db.AuditLogs.Add(new AuditLogEntry { UserName = "Debora Queen", Role = "Admin", Action = "BACKUP", EntityType = "Database", EntityId = Path.GetFileName(path), Summary = $"Sauvegarde SQLite VACUUM INTO créée ({Path.GetFileName(path)})." });
        await db.SaveChangesAsync(ct);
        return path;
    }

    public CsvImportResult ImportBatch(IReadOnlyList<CreatePlayerRequest> rows, IReadOnlyList<CsvImportRowError> parseErrors, string actor = "Debora Queen")
    {
        if (parseErrors.Count > 0 || rows.Count == 0)
        {
            return new CsvImportResult(0, parseErrors.Count, parseErrors, false);
        }

        var errors = new List<CsvImportRowError>();
        var toInsert = new List<Player>();

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var p = new Player
            {
                FirstName = r.FirstName.Trim(),
                LastName = r.LastName.Trim(),
                BirthDate = r.BirthDate,
                Nationality = r.Nationality,
                HeightCm = r.HeightCm,
                WeightKg = r.WeightKg,
                PrimaryPosition = r.PrimaryPosition,
                Club = r.Club,
                Avatar = AvatarProfile.FromSeed(Guid.NewGuid(), r.PrimaryPosition, 10 + i, r.Nationality)
            };
            var v = new PlayerValidator().Validate(p);
            if (!v.IsValid)
            {
                errors.Add(new(i + 2, p.FullName, string.Join(" ", v.Errors.Select(e => e.ErrorMessage))));
                continue;
            }
            p.Evaluations.Add(DefaultEvaluation(p.Id, p.PrimaryPosition));
            p.Performances.Add(new Performance { PlayerId = p.Id, Club = p.Club, Matches = 10, Minutes = 800, Goals = 2, Assists = 2, MatchRating = 6.9 });
            var sc = calculator.Calculate(p);
            p.Archetype = sc.Archetype;
            p.DnaCode = sc.DnaCode;
            toInsert.Add(p);
        }

        if (errors.Count > 0)
        {
            return new CsvImportResult(0, errors.Count, errors, false);
        }

        using var db = dbFactory.CreateDbContext();
        using var tx = db.Database.BeginTransaction();
        db.Players.AddRange(toInsert);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "IMPORT_CSV", EntityType = "Player", EntityId = "BATCH", Summary = $"Import CSV transactionnel réussi ({toInsert.Count} joueurs)." });
        db.SaveChanges();
        tx.Commit();
        return new CsvImportResult(toInsert.Count, 0, [], true);
    }

    private PlayerDetailDto BuildDetail(Player player, IReadOnlyList<Player> allPlayers)
    {
        var score = calculator.Calculate(player);
        var pulse = insights.GetPulse(player);
        var pulseLabel = insights.GetPulseLabel(pulse);
        var projections = insights.GetProjections(player)
            .Select(p => new ProjectionPointDto(p.Horizon, p.Expected, p.LowerBound, p.UpperBound))
            .ToList();
        var similar = insights.FindSimilarPlayers(player, allPlayers, false, 3)
            .Select(s => new SimilarPlayerDto(s.Player.Id, s.Player.FullName, Position(s.Player.PrimaryPosition), s.Player.Club, s.Score, s.SimilarityPct, ToAvatarDto(s.Player.Avatar)))
            .ToList();
        var drills = insights.GetTrainingPlan(player)
            .Select(d => new TrainingDrillDto(d.Criterion, d.TitleFr, d.TitleEn, d.DescriptionFr, d.DescriptionEn, d.CurrentValue, d.PotentialGain, d.Priority))
            .ToList();
        var history = player.Evaluations.OrderBy(x => x.Date)
            .Select((x, i) =>
            {
                var sc = calculator.Calculate(player.WithOnly(x));
                return new HistoryPointDto($"Éval. {i + 1}", Math.Round(sc.PotentialScore, 1), x.Date.ToString("dd/MM"), Math.Round(sc.BaseScore, 1));
            }).ToList();

        var latest = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation { PlayerId = player.Id };
        var latestDto = new EvaluationDetailDto(latest.Id, latest.Date, latest.EvaluatorName, latest.Speed, latest.Endurance, latest.Technique, latest.Dribbling, latest.Passing, latest.Shooting, latest.Vision, latest.Tactics, latest.Discipline, latest.Consistency, latest.Reflexes, latest.Positioning, latest.Distribution, latest.Saves, latest.Handling, latest.Comment);

        return new PlayerDetailDto(
            ToCard(player),
            ToScoreDto(score),
            pulse,
            pulseLabel,
            history,
            projections,
            similar,
            drills,
            player.Careers.OrderByDescending(c => c.StartDate).Select(c => new CareerEntryDto(c.Id, c.ClubName, c.Country, c.StartDate, c.EndDate, c.ArrivalType.ToString(), c.TransferFeeEur, c.Notes)).ToList(),
            player.Injuries.OrderByDescending(i => i.StartDate).Select(i => new InjuryDto(i.Id, i.Type, i.Severity.ToString(), i.StartDate, i.EndDate, i.DurationDays, i.Notes)).ToList(),
            player.Awards.OrderByDescending(a => a.Date).Select(a => new AwardDto(a.Id, a.Season, a.Title, a.Level.ToString(), a.Date)).ToList(),
            EnrichObservations(player.ScoutObservations.OrderByDescending(o => o.Date).ToList()),
            latestDto);
    }

    private static IReadOnlyList<ScoutObservationDto> EnrichObservations(IReadOnlyList<ScoutObservation> list)
    {
        var byPlayer = list.GroupBy(x => x.PlayerId).ToDictionary(g => g.Key, g => g.Select(x => x.OverallNote).ToList());
        return list.Select(o =>
        {
            double? stdDev = null;
            bool alert = false;
            if (byPlayer.TryGetValue(o.PlayerId, out var notes) && notes.Count >= 2)
            {
                var avg = notes.Average();
                stdDev = Math.Round(Math.Sqrt(notes.Average(n => Math.Pow(n - avg, 2))), 2);
                alert = stdDev >= 0.8;
            }
            return new ScoutObservationDto(o.Id, o.PlayerId, o.PlayerName, o.ScoutName, o.ScoutWeight, o.Date, o.Context.ToString(), o.OverallNote, o.TechnicalNote, o.PhysicalNote, o.TacticalNote, o.MentalNote, o.Comment, o.Location, alert, stdDev);
        }).ToList();
    }

    private PlayerCardDto ToCard(Player player)
    {
        var score = calculator.Calculate(player);
        var pulse = insights.GetPulse(player) ?? 0.8;
        var hidden = insights.GetHiddenValue(player);
        var fifa = insights.ComputeFifaStats(player);
        var initials = string.Concat(player.FirstName.FirstOrDefault(), player.LastName.FirstOrDefault()).ToUpperInvariant();
        var pillars = score.Pillars ?? new StarPillars(75, 75, 75, 75, 75);

        return new PlayerCardDto(
            player.Id,
            player.FullName,
            initials,
            player.Age,
            player.Nationality,
            player.Club,
            Position(player.PrimaryPosition),
            player.PrimaryPosition,
            player.SecondaryPosition,
            player.Status.ToString(),
            score.PotentialScore,
            score.BaseScore,
            pulse,
            score.Category.ToString(),
            score.Archetype,
            score.DnaCode,
            player.Evaluations.Count,
            player.Performances.Sum(x => x.Matches),
            player.Performances.Sum(x => x.Goals),
            player.Performances.Sum(x => x.Assists),
            player.Performances.Count > 0 ? Math.Round(player.Performances.Average(x => x.MatchRating), 1) : 7.0,
            score.PotentialScore >= 90 ? "gold" : score.PotentialScore >= 80 ? "cyan" : "violet",
            player.PreferredFoot,
            player.HeightCm,
            player.WeightKg,
            player.MarketValueEur,
            player.BirthDate,
            player.ContractEndDate,
            hidden.Tag,
            hidden.Delta,
            ToAvatarDto(player.Avatar),
            new StarPillarsDto(pillars.Technique, pillars.Physical, pillars.Mental, pillars.Tactical, pillars.Consistency),
            new FifaStatsDto(fifa.Pace, fifa.Shooting, fifa.Passing, fifa.Dribbling, fifa.Defending, fifa.Physical, fifa.IsGoalkeeper),
            player.IsDeleted);
    }

    private static ScoreDto ToScoreDto(StarScoreResult score)
    {
        var p = score.Pillars ?? new StarPillars(75, 75, 75, 75, 75);
        return new ScoreDto(
            score.BaseScore,
            score.AgeFactor,
            score.PotentialScore,
            score.Uncertainty,
            score.Confidence.ToString(),
            score.Category.ToString(),
            score.Archetype,
            score.ArchetypeRule,
            score.DnaCode,
            new StarPillarsDto(p.Technique, p.Physical, p.Mental, p.Tactical, p.Consistency),
            score.Breakdown.Select(x => new BreakdownDto(x.Criterion, x.Weight, x.Value, x.Contribution)).ToList(),
            score.Strengths,
            score.Weaknesses);
    }

    private static AvatarDto ToAvatarDto(AvatarProfile a) => new(a.SkinTone, a.HairStyle, a.HairColor, a.FacialHair, a.JerseyPrimary, a.JerseySecondary, a.JerseyPattern, a.ShirtNumber, a.Expression, a.Accessory);
    private static AvatarProfile ToAvatarModel(AvatarDto a) => new() { SkinTone = a.SkinTone, HairStyle = a.HairStyle, HairColor = a.HairColor, FacialHair = a.FacialHair, JerseyPrimary = a.JerseyPrimary, JerseySecondary = a.JerseySecondary, JerseyPattern = a.JerseyPattern, ShirtNumber = a.ShirtNumber, Expression = a.Expression, Accessory = a.Accessory };
    private static AlertDto ToAlertDto(AlertItem a) => new(a.Id, a.PlayerId, a.PlayerName, a.Type, a.MessageFr, a.MessageEn, a.Severity.ToString(), a.CreatedAt, a.IsRead);

    public static string Position(PlayerPosition p) => p switch
    {
        PlayerPosition.Goalkeeper => "Gardien",
        PlayerPosition.CentreBack => "Défenseur central",
        PlayerPosition.FullBack => "Latéral",
        PlayerPosition.DefensiveMidfielder => "Milieu défensif",
        PlayerPosition.CentralMidfielder => "Relayeur",
        PlayerPosition.Winger => "Ailier",
        _ => "Avant-centre"
    };

    private static Evaluation DefaultEvaluation(Guid id, PlayerPosition position) => new()
    {
        PlayerId = id,
        Speed = position == PlayerPosition.Winger ? 85 : 73,
        Endurance = 76,
        Technique = 78,
        Dribbling = position == PlayerPosition.Winger ? 82 : 73,
        Passing = 79,
        Shooting = position == PlayerPosition.Striker ? 86 : 68,
        Vision = 76,
        Tactics = 75,
        Discipline = 81,
        Consistency = 78,
        Reflexes = position == PlayerPosition.Goalkeeper ? 84 : 20,
        Positioning = position == PlayerPosition.Goalkeeper ? 82 : 20,
        Distribution = position == PlayerPosition.Goalkeeper ? 76 : 20,
        Saves = position == PlayerPosition.Goalkeeper ? 81 : 20,
        Handling = position == PlayerPosition.Goalkeeper ? 75 : 20,
        Comment = "Évaluation initiale NextStar."
    };

    private List<Player> BuildSeedPlayers()
    {
        var specs = new (string First, string Last, string Nat, string Club, PlayerPosition Pos, PlayerPosition? Sec, int BirthYear, int H, decimal W, int Num, double BaseLvl, double TrendStep, PlayerStatus Status, string Skin, string Hair, string HairCol, string Kit1, string Kit2, string Pattern, string Facial, string Acc, int Goals, int Assists, double Rating)[]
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

        var result = new List<Player>();
        for (var i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            var p = new Player
            {
                FirstName = s.First,
                LastName = s.Last,
                Nationality = s.Nat,
                Club = s.Club,
                PrimaryPosition = s.Pos,
                SecondaryPosition = s.Sec,
                BirthDate = new DateOnly(s.BirthYear, (i % 11) + 1, 10 + (i % 15)),
                HeightCm = s.H,
                WeightKg = s.W,
                ShirtNumber = s.Num,
                Status = s.Status,
                PreferredFoot = i % 3 == 0 ? "Gauche" : "Droit",
                MarketValueEur = (decimal)(s.BaseLvl * 18_000 + (i % 4) * 120_000),
                ContractEndDate = i == 3 ? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(58)) : DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(14 + i * 3)),
                Avatar = new AvatarProfile
                {
                    SkinTone = s.Skin,
                    HairStyle = s.Hair,
                    HairColor = s.HairCol,
                    FacialHair = s.Facial,
                    JerseyPrimary = s.Kit1,
                    JerseySecondary = s.Kit2,
                    JerseyPattern = s.Pattern,
                    ShirtNumber = s.Num,
                    Expression = i % 2 == 0 ? "Confident" : "Focused",
                    Accessory = s.Acc
                }
            };

            // Add 4 historical evaluations so Pulse, Projection & Timeline are real
            for (var eIdx = 0; eIdx < 4; eIdx++)
            {
                var offset = (eIdx - 3) * s.TrendStep;
                var lvl = Math.Clamp(s.BaseLvl + offset, 52, 96);
                var isGk = s.Pos == PlayerPosition.Goalkeeper;
                p.Evaluations.Add(new Evaluation
                {
                    PlayerId = p.Id,
                    EvaluatorName = eIdx % 2 == 0 ? "Debora Queen" : "Sébastien Girard",
                    Date = DateTime.UtcNow.AddDays(-(3 - eIdx) * 24),
                    Speed = Math.Clamp(s.Pos is PlayerPosition.Winger or PlayerPosition.FullBack ? lvl + 5 : lvl - 4, 48, 98),
                    Endurance = Math.Clamp(s.Pos is PlayerPosition.FullBack or PlayerPosition.DefensiveMidfielder ? lvl + 4 : lvl - 2, 50, 96),
                    Technique = Math.Clamp(lvl + 1, 50, 96),
                    Dribbling = Math.Clamp(s.Pos == PlayerPosition.Winger ? lvl + 4 : s.Pos == PlayerPosition.CentreBack ? lvl - 12 : lvl - 3, 42, 97),
                    Passing = Math.Clamp(s.Pos is PlayerPosition.CentralMidfielder or PlayerPosition.DefensiveMidfielder ? lvl + 5 : lvl - 2, 48, 96),
                    Shooting = Math.Clamp(s.Pos == PlayerPosition.Striker ? lvl + 6 : s.Pos == PlayerPosition.Winger ? lvl + 1 : lvl - 10, 40, 97),
                    Vision = Math.Clamp(s.Pos == PlayerPosition.CentralMidfielder ? lvl + 5 : lvl - 3, 48, 96),
                    Tactics = Math.Clamp(s.Pos is PlayerPosition.CentreBack or PlayerPosition.DefensiveMidfielder ? lvl + 5 : lvl - 3, 50, 96),
                    Discipline = Math.Clamp(lvl + (i % 5) - 2, 55, 95),
                    Consistency = Math.Clamp(lvl - 1 + (eIdx * 0.5), 55, 95),
                    Reflexes = isGk ? Math.Clamp(lvl + 5, 60, 97) : 18,
                    Positioning = isGk ? Math.Clamp(lvl + 3, 60, 96) : 18,
                    Distribution = isGk ? Math.Clamp(lvl - 1, 55, 94) : 18,
                    Saves = isGk ? Math.Clamp(lvl + 4, 60, 96) : 18,
                    Handling = isGk ? Math.Clamp(lvl, 55, 94) : 18,
                    Comment = eIdx == 3 ? "Évaluation complète de fin de cycle : profil très cohérent dans le projet de jeu." : $"Suivi périodique #{eIdx + 1}."
                });
            }

            p.Performances.Add(new Performance { PlayerId = p.Id, Season = "2025-2026", Club = p.Club, Matches = 16 + (i * 2 % 14), Minutes = 1280 + i * 95, Goals = s.Goals, Assists = s.Assists, YellowCards = i % 4, RedCards = 0, MatchRating = s.Rating });
            p.Careers.Add(new CareerEntry { PlayerId = p.Id, ClubName = $"Centre U17 {s.Nat}", Country = s.Nat, StartDate = new DateOnly(2021, 7, 1), EndDate = new DateOnly(2023, 6, 30), ArrivalType = ArrivalType.Academy, Notes = "Formation initiale et détection régionale." });
            p.Careers.Add(new CareerEntry { PlayerId = p.Id, ClubName = p.Club, Country = s.Nat, StartDate = new DateOnly(2023, 7, 15), EndDate = null, ArrivalType = i % 3 == 0 ? ArrivalType.Transfer : ArrivalType.Academy, TransferFeeEur = i % 3 == 0 ? 180_000m : null, Notes = "Titulaire dans l'effectif principal." });

            if (s.Status == PlayerStatus.Injured)
            {
                p.Injuries.Add(new InjuryRecord { PlayerId = p.Id, Type = "Entorse cheville droite", Severity = InjurySeverity.Moderate, StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-36)), EndDate = null, Notes = "Réathlétisation en cours avec le staff médical." });
            }
            else if (i % 4 == 1)
            {
                p.Injuries.Add(new InjuryRecord { PlayerId = p.Id, Type = "Élongation ischio-jambiers", Severity = InjurySeverity.Minor, StartDate = new DateOnly(2025, 10, 4), EndDate = new DateOnly(2025, 10, 21), Notes = "Retour complet sans rechute." });
            }

            if (s.BaseLvl >= 82)
            {
                p.Awards.Add(new AwardRecord { PlayerId = p.Id, Season = "2024-2025", Title = s.Pos == PlayerPosition.Goalkeeper ? "Meilleur Gardien Espoir" : "Équipe-Type Académie NextStar", Level = AwardLevel.Individual, Date = new DateOnly(2025, 6, 15) });
            }

            var sc = calculator.Calculate(p);
            p.Archetype = sc.Archetype;
            p.DnaCode = sc.DnaCode;
            result.Add(p);
        }

        return result;
    }
}

file static class PlayerStoreExtensions
{
    public static Player WithOnly(this Player player, Evaluation evaluation)
    {
        var copy = new Player { Id = player.Id, FirstName = player.FirstName, LastName = player.LastName, BirthDate = player.BirthDate, PrimaryPosition = player.PrimaryPosition };
        copy.Evaluations.Add(evaluation);
        return copy;
    }
}
