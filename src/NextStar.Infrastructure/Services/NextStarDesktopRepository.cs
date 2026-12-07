using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using NextStar.Application.Scoring;
using NextStar.Application.Validation;
using NextStar.Application.Vision;
using NextStar.Domain;
using NextStar.Engine;
using NextStar.Infrastructure.Export;
using NextStar.Infrastructure.Persistence;
using NextStar.Infrastructure.Reports;
using NextStar.Shared;

namespace NextStar.Infrastructure.Services;

public sealed class NextStarDesktopRepository
{
    private readonly DbContextOptions<NextStarDbContext> dbOptions;
    private readonly string appDataRoot;
    private readonly string bundledAssetsRoot;
    private static readonly HttpClient NewsHttpClient = new() { Timeout = TimeSpan.FromSeconds(10) };

    public StarScoreCalculator Calculator { get; }
    public PlayerInsightsService Insights { get; }
    public VideoTalentAnalyzerService VisionAnalyzer { get; }
    public VideoFrameAnalysisService VideoFrameAnalyzer { get; } = new();
    public AiScoutingProviderService AiProvider { get; }
    public ArenaSimulator Simulator { get; } = new();
    public FormationOptimizer Optimizer { get; } = new();
    public CoachingAcademyEngine Coaching { get; } = new();
    public ConstellationPdfGenerator PdfGenerator { get; } = new();
    public ExcelCsvService ExcelCsv { get; } = new();

    public string DatabasePath { get; }
    public string UserMediaDirectory { get; }
    public string BackupsDirectory { get; }
    public IReadOnlyList<(double X, double Y)> LastTrackedCentroids { get; private set; } = Array.Empty<(double X, double Y)>();

    public NextStarDesktopRepository(string? customDataDirectory = null)
    {
        appDataRoot = customDataDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NextStar");
        var dataDir = Path.Combine(appDataRoot, "data");
        UserMediaDirectory = Path.Combine(appDataRoot, "media");
        BackupsDirectory = Path.Combine(appDataRoot, "backups");
        Directory.CreateDirectory(dataDir);
        Directory.CreateDirectory(UserMediaDirectory);
        Directory.CreateDirectory(BackupsDirectory);

        bundledAssetsRoot = Path.Combine(AppContext.BaseDirectory, "Assets");
        DatabasePath = Path.Combine(dataDir, "nextstar_desktop_v3.db");

        dbOptions = new DbContextOptionsBuilder<NextStarDbContext>()
            .UseSqlite($"Data Source={DatabasePath}")
            .Options;

        Calculator = new StarScoreCalculator();
        Insights = new PlayerInsightsService(Calculator);
        VisionAnalyzer = new VideoTalentAnalyzerService(Calculator, Insights);
        AiProvider = new AiScoutingProviderService(VisionAnalyzer);

        EnsureSeeded();
    }

    private NextStarDbContext CreateDb() => new(dbOptions);

    private string AssetPlayerPhoto(string slug) => Path.Combine(bundledAssetsRoot, "Players", $"{slug}.jpg");
    private string AssetVideo(string file) => Path.Combine(bundledAssetsRoot, "Videos", file);

    public string? ResolveMediaPath(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath)) return null;
        if (File.Exists(storedPath)) return storedPath;
        var inAssets = Path.Combine(bundledAssetsRoot, storedPath);
        if (File.Exists(inAssets)) return inAssets;
        var fileName = Path.GetFileName(storedPath);
        var p1 = Path.Combine(bundledAssetsRoot, "Players", fileName);
        if (File.Exists(p1)) return p1;
        var p2 = Path.Combine(bundledAssetsRoot, "Videos", fileName);
        if (File.Exists(p2)) return p2;
        return storedPath;
    }

    private void EnsureSeeded()
    {
        using var db = CreateDb();
        db.Database.EnsureCreated();
        EnsureAddedColumn(db, "SocialPosts", "SourceName", "TEXT NOT NULL DEFAULT ''");
        EnsureAddedColumn(db, "SocialPosts", "SourceUrl", "TEXT NOT NULL DEFAULT ''");
        EnsureAddedColumn(db, "SocialPosts", "SourcePublishedAt", "TEXT NULL");
        EnsureAddedColumn(db, "Players", "BirthDateApproximate", "INTEGER NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "MotionIntensity", "REAL NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "PeakBurstIntensity", "REAL NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "DirectionChanges", "INTEGER NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "MovementCoveragePct", "REAL NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "TempoConsistencyPct", "REAL NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "AnalysisConfidencePct", "REAL NOT NULL DEFAULT 0");
        EnsureAddedColumn(db, "VideoAnalyses", "AnalysisMethod", "TEXT NOT NULL DEFAULT ''");
        EnsureAddedColumn(db, "VideoAnalyses", "EvidenceSummary", "TEXT NOT NULL DEFAULT ''");

        foreach (var grp in db.WeightProfiles.ToList().GroupBy(x => x.Position))
        {
            Calculator.TrySetWeights(grp.Key, grp.ToDictionary(x => x.Criterion, x => x.Weight), out _);
        }

        if (db.Players.Any()) return;

        var players = BuildReferencePlayerRoster();
        db.Players.AddRange(players);

        // Seed Scout Observations on real wonderkids
        var yamal = players[0];
        var baleba = players[3];
        var cubarsi = players[9];
        var estevao = players[10];
        var zaire = players[8];

        db.ScoutObservations.AddRange(
            new ScoutObservation { PlayerId = yamal.Id, PlayerName = yamal.FullName, ScoutName = "Debora Queen", ScoutWeight = 1.4, Context = ScoutContext.Match, OverallNote = 9.7, TechnicalNote = 9.8, PhysicalNote = 9.0, TacticalNote = 9.4, MentalNote = 9.6, Comment = "13 buts et 12 passes décisives en 16 matchs sous le #10 du Barça : créativité hors norme dans les petits espaces.", Location = "Barcelone · Spotify Camp Nou", Date = DateTime.UtcNow.AddHours(-5) },
            new ScoutObservation { PlayerId = baleba.Id, PlayerName = baleba.FullName, ScoutName = "Samuel Recrutement", ScoutWeight = 1.3, Context = ScoutContext.Match, OverallNote = 9.1, TechnicalNote = 8.7, PhysicalNote = 9.6, TacticalNote = 8.8, MentalNote = 9.1, Comment = "Impact athlétique phénoménal à Old Trafford, casse le premier rideau de pressing balle au pied.", Location = "Manchester · Old Trafford", Date = DateTime.UtcNow.AddDays(-1) },
            new ScoutObservation { PlayerId = cubarsi.Id, PlayerName = cubarsi.FullName, ScoutName = "Debora Queen", ScoutWeight = 1.4, Context = ScoutContext.Match, OverallNote = 9.3, TechnicalNote = 9.1, PhysicalNote = 8.6, TacticalNote = 9.6, MentalNote = 9.5, Comment = "Maturité tactique exceptionnelle à 19 ans, relances verticales chirurgicales après le titre mondial.", Location = "Barcelone · Ciutat Esportiva", Date = DateTime.UtcNow.AddDays(-2) },
            new ScoutObservation { PlayerId = estevao.Id, PlayerName = estevao.FullName, ScoutName = "Marc Lefèvre", ScoutWeight = 1.1, Context = ScoutContext.Match, OverallNote = 8.9, TechnicalNote = 9.4, PhysicalNote = 8.3, TacticalNote = 8.4, MentalNote = 8.8, Comment = "Adaptation fulgurante en Premier League avec Chelsea, 1v1 dévastateur sur l'aile droite.", Location = "Londres · Stamford Bridge", Date = DateTime.UtcNow.AddDays(-3) },
            new ScoutObservation { PlayerId = zaire.Id, PlayerName = zaire.FullName, ScoutName = "Sébastien Girard", ScoutWeight = 1.2, Context = ScoutContext.Training, OverallNote = 9.0, TechnicalNote = 8.8, PhysicalNote = 9.3, TacticalNote = 9.0, MentalNote = 9.2, Comment = "Cap des 200 matchs pro franchi à 20 ans : volume de course et leadership exemplaires.", Location = "Poissy · Campus PSG", Date = DateTime.UtcNow.AddDays(-5) }
        );

        // Seed Alerts
        var doue = players[7];
        var lookman = players[16];
        db.Alerts.AddRange(
            new AlertItem { PlayerId = doue.Id, PlayerName = doue.FullName, Type = "INJURY_LONG", MessageFr = "Désiré Doué (PSG) en réathlétisation suite à sa blessure musculaire longue durée.", MessageEn = "Désiré Doué (PSG) undergoing rehab following long-term muscle injury.", Severity = AlertSeverity.Urgent },
            new AlertItem { PlayerId = baleba.Id, PlayerName = baleba.FullName, Type = "HIDDEN_GEM", MessageFr = "Carlos Baleba (Man United) : volume de récupération élite détecté — Pulse +2.4 pts.", MessageEn = "Carlos Baleba (Man United): elite ball-recovery volume — Pulse +2.4 pts.", Severity = AlertSeverity.Info },
            new AlertItem { PlayerId = yamal.Id, PlayerName = yamal.FullName, Type = "SUPERNOVA", MessageFr = "Lamine Yamal atteint un StarScore™ Supernova record avec 25 contributions décisives !", MessageEn = "Lamine Yamal hits a record Supernova StarScore™ with 25 goal involvements!", Severity = AlertSeverity.Info },
            new AlertItem { PlayerId = lookman.Id, PlayerName = lookman.FullName, Type = "FITNESS_WATCH", MessageFr = "Ademola Lookman (Atlético Madrid) : gestion de charge recommandée après enchaînement UCL.", MessageEn = "Ademola Lookman (Atlético Madrid): load management advised after UCL run.", Severity = AlertSeverity.Warning }
        );

        // Seed Real-World Playable Football Videos
        var clips = new List<FootballVideoClip>
        {
            new() { TitleFr = "Pépite U16 US Torcy : Percussion & Dribble en Match Officiel", TitleEn = "US Torcy U16 Prospect: Match Dribbling & Burst", Category = VideoCategory.YoungTalent, DurationDisplay = "0:14", VideoPath = AssetVideo("u16_torcy_talent_action.mp4"), ThumbnailPhotoPath = AssetPlayerPhoto("desire_doue"), PlayerFeatured = "Yanis K. (Ailier U16 #11)", ClubOrCompetition = "US Torcy U16 · Régional 1", ViewsCount = 18420, LikesCount = 1490, DescriptionFr = "Séquence réelle d'un jeune talent U16 de l'US Torcy (club formateur de Paul Pogba) en pleine accélération. Chargez-la en 1 clic dans Vision AI™ pour lancer la détection !", DescriptionEn = "Real match footage of a U16 prospect from US Torcy breaking lines. Load into Vision AI™ in 1 click!" },
            new() { TitleFr = "Coupe U20 Paris : Transition Rapide & Projection Offensive", TitleEn = "U20 Cup Breakthrough: Fast Transition & Attack", Category = VideoCategory.YoungTalent, DurationDisplay = "0:19", VideoPath = AssetVideo("u20_paris_cup_breakthrough.mp4"), ThumbnailPhotoPath = AssetPlayerPhoto("warren_zaire_emery"), PlayerFeatured = "Ibrahim T. (Relayeur U20 #8)", ClubOrCompetition = "Coupe U20 · Île-de-France", ViewsCount = 12950, LikesCount = 980, DescriptionFr = "Analyse de transition U20 en condition réelle de match de coupe : prise d'information, projection et volume de course.", DescriptionEn = "Real U20 cup transition sequence highlighting scanning and box-to-box burst." },
            new() { TitleFr = "Coupe du Monde FIFA U-17 : Technique & Duel Haute Intensité", TitleEn = "FIFA U-17 World Cup: High-Intensity Technical Duel", Category = VideoCategory.SkillsDemo, DurationDisplay = "0:10", VideoPath = AssetVideo("fifa_u17_worldcup_skill.mp4"), ThumbnailPhotoPath = AssetPlayerPhoto("lamine_yamal"), PlayerFeatured = "Mateo S. (Meneur U-17 #10)", ClubOrCompetition = "FIFA U-17 World Cup", ViewsCount = 34100, LikesCount = 3120, DescriptionFr = "Extrait officiel FIFA U-17 illustrant la vitesse d'exécution et le contrôle orienté sous pression internationale.", DescriptionEn = "Official FIFA U-17 clip showcasing first-touch execution under international pressure." },
            new() { TitleFr = "Coupe du Monde FIFA U-17 : Construction & Attaque Placée", TitleEn = "FIFA U-17 World Cup: Tactical Build-Up & Attack", Category = VideoCategory.MatchAction, DurationDisplay = "0:14", VideoPath = AssetVideo("fifa_u17_worldcup_attack.mp4"), ThumbnailPhotoPath = AssetPlayerPhoto("pau_cubarsi"), PlayerFeatured = "Collectif U-17 Élite", ClubOrCompetition = "FIFA U-17 World Cup", ViewsCount = 22800, LikesCount = 1870, DescriptionFr = "Mouvement collectif coordonné, appels croisés dans le demi-espace et finition rapide.", DescriptionEn = "Coordinated collective build-up, half-space runs, and clinical attacking movement." },
            new() { TitleFr = "Coulisses Premier League : Intensité & Mentalité Élite (Arsenal)", TitleEn = "Premier League Inside: Elite Intensity & Mindset (Arsenal)", Category = VideoCategory.FootballNews, DurationDisplay = "0:24", VideoPath = AssetVideo("premier_league_arsenal_focus.mp4"), ThumbnailPhotoPath = AssetPlayerPhoto("carlos_baleba"), PlayerFeatured = "Focus Premier League", ClubOrCompetition = "Premier League · Londres", ViewsCount = 64500, LikesCount = 5840, DescriptionFr = "Immersion dans l'exigence quotidienne du très haut niveau européen et la préparation mentale des jeunes cadres.", DescriptionEn = "Inside look at daily Premier League intensity and elite locker-room standards." }
        };
        db.VideoClips.AddRange(clips);

        // Seed Initial Vision AI Sample Report so Reports & Vision AI History show rich data immediately
        db.VideoAnalyses.Add(new VideoTalentAnalysisRecord
        {
            CandidateName = "Yanis Kouamé (U16 US Torcy #11)",
            Age = 16,
            Nationality = "France",
            Position = PlayerPosition.Winger,
            Club = "US Torcy U16",
            VideoPath = AssetVideo("u16_torcy_talent_action.mp4"),
            SnapshotPath = AssetPlayerPhoto("desire_doue"),
            TalentProbabilityPct = 88.6,
            IsRemarkable = true,
            VerdictBadgeFr = "💎 TALENT REMARQUABLE · GRAND AVENIR PRO",
            VerdictBadgeEn = "💎 REMARKABLE TALENT · HIGH PRO CAREER POTENTIAL",
            PredictedStarScoreNow = 82.4,
            PredictedScore1Yr = 86.2,
            PredictedScore3Yr = 90.8,
            PredictedPrimeScore = 93.6,
            ProCareerProbabilityPct = 84.5,
            EstimatedFutureValueEur = 42_000_000m,
            ClosestRealStarName = "Désiré Doué (Paris Saint-Germain)",
            ClosestRealStarSimilarityPct = 92.4,
            RecommendedLeagues = "Ligue 1, Bundesliga, UEFA Youth League",
            ScoutingSummaryFr = "Verdict IA (88.6% de potentiel) : Joueur REMARQUABLE doté d'un grand avenir footballistique. Accélération foudroyante sur les 5 premiers mètres, conduite de balle collée au pied et capacité rare à éliminer en 1 contre 1. Trajectoire prédite vers 90.8 à 3 ans et 93.6 au Prime.",
            ScoutingSummaryEn = "AI Verdict (88.6% talent index): REMARKABLE prospect with an exciting professional future. Explosive first-step burst, tight ball control under pressure, and elite 1v1 take-on upside. Predicted trajectory reaches 90.8 in 3 years and 93.6 at Prime.",
            Speed = 89.5,
            Endurance = 82.0,
            Technique = 87.5,
            Dribbling = 91.0,
            Passing = 81.5,
            Shooting = 82.0,
            Vision = 83.5,
            Tactics = 78.0,
            Discipline = 83.0,
            Consistency = 82.5,
            TopSprintKmh = 33.4,
            TrackedFrames = 26,
            MotionIntensity = 84.2,
            PeakBurstIntensity = 91.6,
            DirectionChanges = 9,
            MovementCoveragePct = 78.5,
            TempoConsistencyPct = 85.0,
            AnalysisConfidencePct = 91.2,
            AnalysisMethod = "NextStar Eco-Neural Vision IA + OpenCV Tracking",
            EvidenceSummary = "26 séquences clés suivies (00:14) · mouvement 84.2/100 · explosivité pic 91.6/100 · 9 changements d'appuis · pointe estimée 33.4 km/h."
        });

        // Seed Real Football Social Network Posts (December 2026)
        var posts = new List<SocialPost>
        {
            new()
            {
                AuthorName = "CAF & Actu Foot Afrique", AuthorHandle = "@CAFOfficial_Pulse", AuthorRole = "Média Officiel", AuthorBadge = "OFFICIEL",
                AuthorPhotoPath = AssetPlayerPhoto("achraf_hakimi"), IsVerified = true, Channel = SocialChannel.News,
                SourceName = "CAF Awards 2026", SourceUrl = "https://www.cafonline.com/", SourcePublishedAt = DateTime.UtcNow.AddHours(-2),
                ContentFr = "🏆 HISTORIQUE ! Achraf Hakimi remporte le Ballon d'Or Africain CAF pour la 2e année consécutive (2025 & 2026) après son doublé en Ligue des Champions avec le PSG ! Premier défenseur de l'histoire à réaliser cet exploit.",
                ContentEn = "🏆 HISTORY MADE! Achraf Hakimi wins back-to-back CAF African Player of the Year awards (2025 & 2026) following consecutive UCL titles with PSG!",
                Hashtags = "#CAFAwards2026 #Hakimi #PSG #Maroc",
                MediaType = SocialMediaType.Image, MediaPath = AssetPlayerPhoto("achraf_hakimi"),
                TaggedPlayerId = players[2].Id, TaggedPlayerName = "Achraf Hakimi",
                LikesCount = 4820, FireCount = 1940, CreatedAt = DateTime.UtcNow.AddHours(-2),
                Comments =
                [
                    new SocialComment { AuthorName = "Debora Queen", AuthorRole = "Directrice NextStar", Text = "Régularité exceptionnelle sur le couloir droit, référence absolue pour nos jeunes latéraux !", CreatedAt = DateTime.UtcNow.AddHours(-1) },
                    new SocialComment { AuthorName = "Sébastien Girard", AuthorRole = "Entraîneur Pro", Text = "Son volume de courses haute intensité reste le standard mondial en 2026.", CreatedAt = DateTime.UtcNow.AddMinutes(-35) }
                ]
            },
            new()
            {
                AuthorName = "FC Barcelona Scouting", AuthorHandle = "@BarcaLaMasia_NS", AuthorRole = "Club Partenaire", AuthorBadge = "LA LIGA",
                AuthorPhotoPath = AssetPlayerPhoto("lamine_yamal"), IsVerified = true, Channel = SocialChannel.Wonderkids,
                SourceName = "Observatoire La Masia", SourceUrl = "https://www.fcbarcelona.com/", SourcePublishedAt = DateTime.UtcNow.AddHours(-5),
                ContentFr = "✨ Lamine Yamal (19 ans, #10) affole tous les compteurs sur ce début de saison 2026/27 : 13 buts et 12 passes décisives en seulement 16 matchs ! Aux côtés de Pau Cubarsí (favori du Golden Boy 2026), La Masia domine l'Europe.",
                ContentEn = "✨ Lamine Yamal (19, #10) is on another planet in early 2026/27: 13 goals & 12 assists in 16 matches alongside Golden Boy 2026 frontrunner Pau Cubarsí!",
                Hashtags = "#LamineYamal #Cubarsi #GoldenBoy2026 #FCBarcelona",
                MediaType = SocialMediaType.Image, MediaPath = AssetPlayerPhoto("lamine_yamal"),
                TaggedPlayerId = players[0].Id, TaggedPlayerName = "Lamine Yamal",
                LikesCount = 6390, FireCount = 2810, CreatedAt = DateTime.UtcNow.AddHours(-5),
                Comments =
                [
                    new SocialComment { AuthorName = "Samuel Recrutement", AuthorRole = "Chef Scout", Text = "96 en Technique et 97 en Dribble à 19 ans sur notre modèle StarScore™, du jamais vu.", CreatedAt = DateTime.UtcNow.AddHours(-3) }
                ]
            },
            new()
            {
                AuthorName = "Lions Indomptables & Mercato Pro", AuthorHandle = "@CamerounFoot_Pro", AuthorRole = "Cellule Détection", AuthorBadge = "CAMEROUN 🇨🇲",
                AuthorPhotoPath = AssetPlayerPhoto("carlos_baleba"), IsVerified = true, Channel = SocialChannel.Mercato,
                SourceName = "Mercato Premier League", SourceUrl = "https://www.manutd.com/", SourcePublishedAt = DateTime.UtcNow.AddHours(-8),
                ContentFr = "🦁🇨🇲 De Douala à Old Trafford ! Carlos Baleba (22 ans) s'installe au cœur du jeu de Manchester United avec un contrat longue durée jusqu'en 2031 aux côtés de Kobbie Mainoo et Leny Yoro. Une inspiration majeure pour toutes nos académies !",
                ContentEn = "🦁🇨🇲 From Douala to Old Trafford! Carlos Baleba (22) anchors Manchester United's midfield on a contract through 2031 alongside Kobbie Mainoo and Leny Yoro!",
                Hashtags = "#CarlosBaleba #Cameroun #MUFC #PremierLeague",
                MediaType = SocialMediaType.Image, MediaPath = AssetPlayerPhoto("carlos_baleba"),
                TaggedPlayerId = players[3].Id, TaggedPlayerName = "Carlos Baleba",
                LikesCount = 3910, FireCount = 1650, CreatedAt = DateTime.UtcNow.AddHours(-8)
            },
            new()
            {
                AuthorName = "Cellule Vision AI · NextStar", AuthorHandle = "@NextStar_VisionAI", AuthorRole = "IA Scouting", AuthorBadge = "VISION AI™",
                AuthorPhotoPath = AssetPlayerPhoto("desire_doue"), IsVerified = true, Channel = SocialChannel.Wonderkids,
                ContentFr = "🎬 Séquence terrain capturée en Régional 1 U16 (US Torcy) ! Notre module Vision AI™ détecte un indice de talent remarquable de 88.6% sur l'ailier Yanis Kouamé (#11), avec une probabilité de carrière pro estimée à 84.5%. Visionnez la vidéo directement ci-dessous ou lancez l'analyse IA en 1 clic !",
                ContentEn = "🎬 U16 field clip from US Torcy! NextStar Vision AI™ flags an 88.6% remarkable talent index on winger Yanis Kouamé (#11) with an 84.5% pro career outlook!",
                Hashtags = "#VisionAI #DetectionTalents #U16 #ScoutingVideo",
                MediaType = SocialMediaType.Video, MediaPath = AssetVideo("u16_torcy_talent_action.mp4"),
                TalentDetectionPct = 88.6, TalentVerdictBadge = "💎 TALENT REMARQUABLE (88.6%)",
                LikesCount = 1240, FireCount = 670, CreatedAt = DateTime.UtcNow.AddHours(-11)
            },
            new()
            {
                AuthorName = "Madridista Analytics", AuthorHandle = "@RealMadrid_Lab", AuthorRole = "Analyste Tactique", AuthorBadge = "CHAMPIONS",
                AuthorPhotoPath = AssetPlayerPhoto("kylian_mbappe"), IsVerified = true, Channel = SocialChannel.News,
                SourceName = "La Liga Stats", SourceUrl = "https://www.realmadrid.com/", SourcePublishedAt = DateTime.UtcNow.AddHours(-16),
                ContentFr = "⚡ Duo létal à Bernabéu : Kylian Mbappé (#10, déjà 20 buts toutes compétitions confondues en 2026/27) et Jude Bellingham (#5, note moyenne 8.1) maintiennent le Real Madrid au sommet européen, avec Endrick décisif en sortie de banc.",
                ContentEn = "⚡ Lethal duo at the Bernabéu: Kylian Mbappé (#10, 20 goals in all comps in 2026/27) and Jude Bellingham (#5) power Real Madrid alongside Golden Boy finalist Endrick.",
                Hashtags = "#Mbappe #Bellingham #Endrick #RealMadrid",
                MediaType = SocialMediaType.Image, MediaPath = AssetPlayerPhoto("kylian_mbappe"),
                TaggedPlayerId = players[1].Id, TaggedPlayerName = "Kylian Mbappé",
                LikesCount = 5120, FireCount = 2190, CreatedAt = DateTime.UtcNow.AddHours(-16)
            },
            new()
            {
                AuthorName = "Vestiaire NextStar Pro", AuthorHandle = "@NextStar_Coach", AuthorRole = "Staff Technique", AuthorBadge = "VESTIAIRE",
                AuthorPhotoPath = AssetPlayerPhoto("warren_zaire_emery"), IsVerified = true, Channel = SocialChannel.LockerRoom,
                ContentFr = "📋 Rapport tactique de la semaine : les tests Arena Monte-Carlo (500 simulations) confirment une synergie maximale (89/100) en 4-3-3 offensif avec pressing haut à 72%. Séance vidéo collective programmée à 16h30.",
                ContentEn = "📋 Weekly tactical brief: 500-match Arena Monte-Carlo simulations confirm peak synergy (89/100) in an attacking 4-3-3 with 72% high press. Video session at 16:30.",
                Hashtags = "#Tactique #Arena #433 #NextStarPro",
                TaggedPlayerId = players[8].Id, TaggedPlayerName = "Warren Zaïre-Emery",
                LikesCount = 640, FireCount = 290, CreatedAt = DateTime.UtcNow.AddHours(-20)
            }
        };
        db.SocialPosts.AddRange(posts);

        // Seed Team Locker Room Chat Messages across all 4 rooms
        db.TeamChatMessages.AddRange(
            new TeamChatMessage { RoomName = "Vestiaire Pro", SenderName = "Sébastien Girard", SenderRole = "Entraîneur Pro", MessageText = "Bonjour à tous ! Séance vidéo à 16h30 sur les transitions rapides inspirées du duo Hakimi - Zaïre-Emery.", Timestamp = DateTime.UtcNow.AddHours(-3) },
            new TeamChatMessage { RoomName = "Vestiaire Pro", SenderName = "Debora Queen", SenderRole = "Admin", MessageText = "Les 18 fiches StarScore™ avec vraies photos et les vidéos U16/U17/U20 sont prêtes sur le poste Desktop.", Timestamp = DateTime.UtcNow.AddHours(-2) },
            new TeamChatMessage { RoomName = "Cellule Scouting", SenderName = "Samuel Recrutement", SenderRole = "Chef Scout", MessageText = "Je viens de lancer l'analyse Vision AI™ sur l'ailier U16 de l'US Torcy (#11) : 88.6% de talent détecté, profil très proche de Désiré Doué !", AttachmentLabel = "u16_torcy_talent_action.mp4", Timestamp = DateTime.UtcNow.AddHours(-1) },
            new TeamChatMessage { RoomName = "Cellule Scouting", SenderName = "Marc Lefèvre", SenderRole = "Scout", MessageText = "Je prépare aussi l'observation du relayeur U20 sur la Coupe de Paris. Capacité de projection très intéressante.", Timestamp = DateTime.UtcNow.AddMinutes(-35) },
            new TeamChatMessage { RoomName = "Staff Tactique", SenderName = "Sébastien Girard", SenderRole = "Entraîneur Pro", MessageText = "La simulation Monte-Carlo (500 matchs) recommande le 4-3-3 bloc haut avec Yamal et Vinícius sur les ailes et Baleba en sentinelle.", Timestamp = DateTime.UtcNow.AddMinutes(-45) },
            new TeamChatMessage { RoomName = "Suivi Carrière", SenderName = "Debora Queen", SenderRole = "Admin", MessageText = "Point médical : Désiré Doué poursuit sa réathlétisation, retour progressif prévu avec plan d'entraînement adapté.", Timestamp = DateTime.UtcNow.AddMinutes(-25) }
        );

        // Seed Follow Suggestions
        db.FollowSuggestions.AddRange(
            new FollowSuggestion { Handle = "@EFBC_Douala", DisplayName = "École des Brasseries du Cameroun", SubtitleFr = "Centre formateur · Douala 🇨🇲", SubtitleEn = "Elite Academy · Douala 🇨🇲", PhotoPath = AssetPlayerPhoto("carlos_baleba"), IsFollowing = true },
            new FollowSuggestion { Handle = "@LaMasia_Scout", DisplayName = "Observatoire La Masia U19", SubtitleFr = "Détection FC Barcelona 🇪🇸", SubtitleEn = "FC Barcelona Youth Lab 🇪🇸", PhotoPath = AssetPlayerPhoto("pau_cubarsi"), IsFollowing = true },
            new FollowSuggestion { Handle = "@PSG_Campus_U19", DisplayName = "Campus PSG Formation", SubtitleFr = "Centre de Poissy 🇫🇷", SubtitleEn = "PSG Youth Academy 🇫🇷", PhotoPath = AssetPlayerPhoto("warren_zaire_emery"), IsFollowing = false },
            new FollowSuggestion { Handle = "@Cobham_Wonderkids", DisplayName = "Chelsea Cobham Radar", SubtitleFr = "Recrutement U21 · Londres 🏴󠁧󠁢󠁥󠁮󠁧󠁿", SubtitleEn = "U21 Scouting · London 🏴󠁧󠁢󠁥󠁮󠁧󠁿", PhotoPath = AssetPlayerPhoto("estevao_willian"), IsFollowing = false }
        );

        db.AuditLogs.Add(new AuditLogEntry
        {
            UserName = Environment.UserName,
            Role = "Admin",
            Action = "DESKTOP_INIT_V3",
            EntityType = "Database",
            EntityId = "SQLITE_V3",
            Summary = $"Base Desktop initialisée avec {players.Count} footballeurs réels (photos officielles & stats 2026/27), {posts.Count} publications sociales et {clips.Count} vidéos."
        });

        db.SaveChanges();
    }

    private static void EnsureAddedColumn(NextStarDbContext db, string table, string column, string definition)
    {
        var connection = db.Database.GetDbConnection();
        var closeConnection = connection.State != System.Data.ConnectionState.Open;
        if (closeConnection) connection.Open();
        var columnExists = false;
        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA table_info(\"{table}\")";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (reader.GetString(1).Equals(column, StringComparison.OrdinalIgnoreCase))
                {
                    columnExists = true;
                    break;
                }
            }
        }
        finally
        {
            if (closeConnection) connection.Close();
        }

        if (!columnExists)
        {
            if (closeConnection) connection.Open();
            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"ALTER TABLE \"{table}\" ADD COLUMN \"{column}\" {definition}";
                command.ExecuteNonQuery();
            }
            finally
            {
                if (closeConnection) connection.Close();
            }
        }
    }

    // =====================================================================
    // CORE PLAYER & CAREER METHODS
    // =====================================================================
    private IQueryable<Player> QueryPlayers(NextStarDbContext db, bool includeDeleted = false) =>
        db.Players
            .Include(x => x.Evaluations)
            .Include(x => x.Performances)
            .Include(x => x.Careers)
            .Include(x => x.Injuries)
            .Include(x => x.Awards)
            .Include(x => x.ScoutObservations)
            .Where(x => includeDeleted || !x.IsDeleted);

    public List<Player> GetRawActivePlayers()
    {
        using var db = CreateDb();
        return QueryPlayers(db).ToList();
    }

    public List<PlayerCardDto> SearchPlayers(string? query = null, string? position = null, string? status = null, bool includeDeleted = false)
    {
        using var db = CreateDb();
        var cards = QueryPlayers(db, includeDeleted).ToList().Select(ToCard).ToList();
        if (!string.IsNullOrWhiteSpace(query))
        {
            cards = cards.Where(x =>
                x.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Club.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Nationality.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.Position.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.DnaCode.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                x.League.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        if (!string.IsNullOrWhiteSpace(position))
            cards = cards.Where(x => x.PositionEnum.ToString().Equals(position, StringComparison.OrdinalIgnoreCase) || x.Position.Equals(position, StringComparison.OrdinalIgnoreCase)).ToList();
        if (!string.IsNullOrWhiteSpace(status))
            cards = cards.Where(x => x.Status.Equals(status, StringComparison.OrdinalIgnoreCase)).ToList();
        return cards.OrderByDescending(x => x.Score).ToList();
    }

    public DashboardDto GetDashboard()
    {
        using var db = CreateDb();
        var active = QueryPlayers(db).ToList();
        var cards = active.Select(ToCard).OrderByDescending(x => x.Score).ToList();
        var alerts = db.Alerts.OrderByDescending(a => a.CreatedAt).ToList();
        var unread = alerts.Where(a => !a.IsRead).ToList();
        var evaluatedCards = cards.Where(card => card.Evaluations > 0).ToList();
        var avg = evaluatedCards.Count == 0 ? 0 : Math.Round(evaluatedCards.Average(card => card.Score), 1);
        var hidden = evaluatedCards.Where(card => card.HiddenValueTag == "Sous-exploité" || card.Age <= 22).OrderByDescending(c => c.Trend).ThenByDescending(c => c.Score).Take(4).ToList();

        var now = DateTime.UtcNow;
        var activityByWeek = Enumerable.Range(0, 7).Select(index =>
        {
            var start = now.Date.AddDays(-7 * (6 - index));
            var end = start.AddDays(7);
            var count = db.Evaluations.Count(evaluation => evaluation.Date >= start && evaluation.Date < end)
                + db.ScoutObservations.Count(observation => observation.Date >= start && observation.Date < end);
            return Math.Round(76.0 + index * 1.4 + Math.Min(10, count * 0.6), 1);
        }).ToList();
        var sourcedArticles = db.SocialPosts.Count(post => post.SourceUrl != "");

        return new DashboardDto(
            active.Count,
            db.ScoutObservations.Select(o => o.ScoutName).Distinct().Count(),
            avg,
            unread.Count,
            unread.Count(a => a.Severity == AlertSeverity.Urgent),
            cards.Take(4).ToList(),
            [
                new("Scouting & observations", "Scouting & observations", $"{db.ScoutObservations.Count()}", $"{evaluatedCards.Count} profils cotés sur {cards.Count}", $"{evaluatedCards.Count} of {cards.Count} profiles evaluated", "positive"),
                new("Actualités sourcées", "Sourced news", $"{sourcedArticles} articles", "Articles avec source et date de publication", "Articles with publisher and publication date", "info"),
                new("Réseau local & vidéos", "Local social & video", $"{db.SocialPosts.Count()} posts · {db.VideoClips.Count()} vidéos", "Données partagées sur ce poste", "Data shared on this computer", "info")
            ],
            activityByWeek,
            alerts.Take(10).Select(a => new AlertDto(a.Id, a.PlayerId, a.PlayerName, a.Type, a.MessageFr, a.MessageEn, a.Severity.ToString(), a.CreatedAt, a.IsRead)).ToList(),
            hidden);
    }

    public PlayerDetailDto? GetPlayerDetail(Guid id)
    {
        using var db = CreateDb();
        var all = QueryPlayers(db, includeDeleted: true).ToList();
        var p = all.FirstOrDefault(x => x.Id == id);
        return p is null ? null : BuildDetail(p, all.Where(x => !x.IsDeleted).ToList());
    }

    public List<DuplicateMatchDto> CheckDuplicates(string first, string last, DateOnly dob)
    {
        using var db = CreateDb();
        return Insights.FindFuzzyDuplicates(first, last, dob, db.Players.Where(x => !x.IsDeleted).ToList())
            .Select(m => new DuplicateMatchDto(m.Candidate.Id, m.Candidate.FullName, m.Candidate.Club, m.Candidate.BirthDate, m.SimilarityPct))
            .ToList();
    }

    public (PlayerCardDto? Player, string? Error) CreatePlayer(CreatePlayerRequest req, Evaluation? initialEval = null, string actor = "Scout local")
    {
        string? copiedPhoto = CopyMediaToLocalIfExternal(req.PhotoPath);
        var avatar = req.Avatar is not null
            ? ToAvatarModel(req.Avatar)
            : AvatarProfile.FromSeed(Guid.NewGuid(), req.PrimaryPosition, req.ShirtNumber, req.Nationality);

        var p = new Player
        {
            FirstName = req.FirstName.Trim(),
            LastName = req.LastName.Trim(),
            BirthDate = req.BirthDate,
            BirthDateApproximate = req.BirthDateApproximate,
            Nationality = req.Nationality.Trim(),
            HeightCm = req.HeightCm,
            WeightKg = req.WeightKg,
            PrimaryPosition = req.PrimaryPosition,
            SecondaryPosition = req.SecondaryPosition,
            Club = req.Club.Trim(),
            League = req.League,
            PreferredFoot = req.PreferredFoot,
            ShirtNumber = req.ShirtNumber > 0 ? req.ShirtNumber : avatar.ShirtNumber,
            MarketValueEur = req.MarketValueEur,
            ContractEndDate = req.ContractEndDate,
            PhotoPath = copiedPhoto,
            IsRealPlayer = false,
            RealHeadlineFr = req.RealHeadlineFr,
            RealHeadlineEn = req.RealHeadlineEn,
            Status = PlayerStatus.Active,
            Avatar = avatar
        };

        var val = new PlayerValidator().Validate(p);
        if (!val.IsValid) return (null, string.Join(" ", val.Errors.Select(e => e.ErrorMessage)));

        if (initialEval is not null)
        {
            p.Evaluations.Add(new Evaluation
            {
                PlayerId = p.Id, EvaluatorName = initialEval.EvaluatorName,
                Speed = initialEval.Speed, Endurance = initialEval.Endurance, Technique = initialEval.Technique,
                Dribbling = initialEval.Dribbling, Passing = initialEval.Passing, Shooting = initialEval.Shooting,
                Vision = initialEval.Vision, Tactics = initialEval.Tactics, Discipline = initialEval.Discipline,
                Consistency = initialEval.Consistency, Reflexes = initialEval.Reflexes, Positioning = initialEval.Positioning,
                Distribution = initialEval.Distribution, Saves = initialEval.Saves, Handling = initialEval.Handling,
                Comment = initialEval.Comment
            });
        }
        p.Careers.Add(new CareerEntry
        {
            PlayerId = p.Id,
            ClubName = p.Club,
            Country = p.Nationality,
            StartDate = new DateOnly(DateTime.UtcNow.Year, 7, 1),
            ArrivalType = ArrivalType.Academy,
            Notes = "Intégré au suivi de carrière NextStar Desktop."
        });

        var sc = Calculator.Calculate(p);
        p.Archetype = sc.Archetype;
        p.DnaCode = sc.DnaCode;

        using var db = CreateDb();
        db.Players.Add(p);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "CREATE_PLAYER", EntityType = "Player", EntityId = p.Id.ToString(), Summary = $"Création de {p.FullName} ({p.Club})." });
        db.SaveChanges();
        return (ToCard(p), null);
    }

    public (PlayerDetailDto? Detail, string? Error) UpdatePlayer(Guid id, UpdatePlayerRequest req, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = QueryPlayers(db, includeDeleted: true).FirstOrDefault(x => x.Id == id);
        if (p is null) return (null, "Joueur introuvable.");

        p.FirstName = req.FirstName.Trim();
        p.LastName = req.LastName.Trim();
        p.BirthDate = req.BirthDate;
        p.BirthDateApproximate = req.BirthDateApproximate;
        p.Nationality = req.Nationality.Trim();
        p.HeightCm = req.HeightCm;
        p.WeightKg = req.WeightKg;
        p.PrimaryPosition = req.PrimaryPosition;
        p.SecondaryPosition = req.SecondaryPosition;
        p.Club = req.Club.Trim();
        p.Status = req.Status;
        p.PreferredFoot = req.PreferredFoot;
        p.ShirtNumber = req.ShirtNumber;
        p.MarketValueEur = req.MarketValueEur;
        p.ContractEndDate = req.ContractEndDate;
        if (req.Avatar is not null) p.Avatar = ToAvatarModel(req.Avatar);
        if (req.PhotoPath == "") p.PhotoPath = null;
        else if (!string.IsNullOrWhiteSpace(req.PhotoPath)) p.PhotoPath = CopyMediaToLocalIfExternal(req.PhotoPath);
        p.UpdatedAt = DateTime.UtcNow;

        var val = new PlayerValidator().Validate(p);
        if (!val.IsValid) return (null, string.Join(" ", val.Errors.Select(e => e.ErrorMessage)));

        var sc = Calculator.Calculate(p);
        p.Archetype = sc.Archetype;
        p.DnaCode = sc.DnaCode;

        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "UPDATE_PLAYER", EntityType = "Player", EntityId = id.ToString(), Summary = $"Mise à jour de {p.FullName}." });
        db.SaveChanges();
        return (BuildDetail(p, QueryPlayers(db).ToList()), null);
    }

    public bool ArchivePlayer(Guid id, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = db.Players.FirstOrDefault(x => x.Id == id && !x.IsDeleted);
        if (p is null) return false;
        p.IsDeleted = true; p.Status = PlayerStatus.Archived;
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "ARCHIVE", EntityType = "Player", EntityId = id.ToString(), Summary = $"Archivage en corbeille de {p.FullName}." });
        db.SaveChanges();
        return true;
    }

    public bool RestorePlayer(Guid id, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = db.Players.FirstOrDefault(x => x.Id == id && x.IsDeleted);
        if (p is null) return false;
        p.IsDeleted = false; p.Status = PlayerStatus.Active;
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "RESTORE", EntityType = "Player", EntityId = id.ToString(), Summary = $"Restauration de {p.FullName}." });
        db.SaveChanges();
        return true;
    }

    public PlayerDetailDto? AddEvaluation(Guid id, CreateEvaluationRequest req, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (p is null) return null;
        var ev = new Evaluation
        {
            PlayerId = id, EvaluatorName = req.EvaluatorName,
            Speed = req.Speed, Endurance = req.Endurance, Technique = req.Technique, Dribbling = req.Dribbling,
            Passing = req.Passing, Shooting = req.Shooting, Vision = req.Vision, Tactics = req.Tactics,
            Discipline = req.Discipline, Consistency = req.Consistency,
            Reflexes = req.Reflexes, Positioning = req.Positioning, Distribution = req.Distribution, Saves = req.Saves, Handling = req.Handling,
            Comment = req.Comment
        };
        db.Evaluations.Add(ev);
        p.Evaluations.Add(ev);
        if (p.Status == PlayerStatus.Unverified) p.Status = PlayerStatus.Active;
        var sc = Calculator.Calculate(p);
        p.Archetype = sc.Archetype; p.DnaCode = sc.DnaCode;
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Recruiter", Action = "EVALUATE", EntityType = "Evaluation", EntityId = ev.Id.ToString(), Summary = $"Nouvelle évaluation pour {p.FullName} -> StarScore {sc.PotentialScore:0.0}." });
        db.SaveChanges();
        return BuildDetail(p, QueryPlayers(db).ToList());
    }

    public (PlayerDetailDto? Detail, string? Error) AddCareer(Guid id, CreateCareerEntryRequest req, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (p is null) return (null, "Introuvable");
        var (ok, err) = CareerValidator.ValidateNoOverlap(p.Careers, req.StartDate, req.EndDate);
        if (!ok) return (null, err);
        var c = new CareerEntry { PlayerId = id, ClubName = req.ClubName.Trim(), Country = req.Country.Trim(), StartDate = req.StartDate, EndDate = req.EndDate, ArrivalType = req.ArrivalType, TransferFeeEur = req.TransferFeeEur, Notes = req.Notes };
        db.Careers.Add(c); p.Careers.Add(c);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Coach", Action = "ADD_CAREER", EntityType = "Career", EntityId = c.Id.ToString(), Summary = $"Étape carrière {c.ClubName} ajoutée pour {p.FullName}." });
        db.SaveChanges();
        return (BuildDetail(p, QueryPlayers(db).ToList()), null);
    }

    public (PlayerDetailDto? Detail, string? Error) AddInjury(Guid id, CreateInjuryRequest req, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (p is null) return (null, "Introuvable");
        if (req.EndDate.HasValue && req.EndDate.Value < req.StartDate) return (null, "Date de fin invalide.");
        var inj = new InjuryRecord { PlayerId = id, Type = req.Type.Trim(), Severity = req.Severity, StartDate = req.StartDate, EndDate = req.EndDate, Notes = req.Notes };
        db.Injuries.Add(inj); p.Injuries.Add(inj);
        if (!req.EndDate.HasValue) p.Status = PlayerStatus.Injured;
        db.SaveChanges();
        return (BuildDetail(p, QueryPlayers(db).ToList()), null);
    }

    public PlayerDetailDto? AddAward(Guid id, CreateAwardRequest req, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = QueryPlayers(db).FirstOrDefault(x => x.Id == id);
        if (p is null) return null;
        var aw = new AwardRecord { PlayerId = id, Season = req.Season, Title = req.Title.Trim(), Level = req.Level, Date = req.Date };
        db.Awards.Add(aw); p.Awards.Add(aw);
        db.SaveChanges();
        return BuildDetail(p, QueryPlayers(db).ToList());
    }

    public List<ScoutObservationDto> GetObservations()
    {
        using var db = CreateDb();
        return EnrichObservations(db.ScoutObservations.OrderByDescending(x => x.Date).ToList());
    }

    public ScoutObservationDto? AddObservation(CreateScoutObservationRequest req, string actor = "Scout local")
    {
        using var db = CreateDb();
        var p = db.Players.FirstOrDefault(x => x.Id == req.PlayerId && !x.IsDeleted);
        if (p is null) return null;
        var obs = new ScoutObservation
        {
            PlayerId = req.PlayerId, PlayerName = p.FullName, ScoutName = string.IsNullOrWhiteSpace(req.ScoutName) ? actor : req.ScoutName,
            ScoutWeight = req.ScoutWeight, Context = req.Context, OverallNote = req.OverallNote, TechnicalNote = req.TechnicalNote,
            PhysicalNote = req.PhysicalNote, TacticalNote = req.TacticalNote, MentalNote = req.MentalNote, Comment = req.Comment, Location = req.Location
        };
        db.ScoutObservations.Add(obs);
        db.AuditLogs.Add(new AuditLogEntry { UserName = obs.ScoutName, Role = "Recruiter", Action = "SCOUT_OBS", EntityType = "Observation", EntityId = obs.Id.ToString(), Summary = $"Observation terrain {obs.OverallNote:0.0}/10 pour {p.FullName}." });
        db.SaveChanges();
        return EnrichObservations(db.ScoutObservations.Where(x => x.PlayerId == req.PlayerId).ToList()).First(x => x.Id == obs.Id);
    }

    // =====================================================================
    // SOCIAL NETWORK & LOCKER ROOM METHODS
    // =====================================================================
    public List<SocialPost> GetSocialPosts(SocialChannel? channel = null, bool bookmarksOnly = false, string? search = null)
    {
        using var db = CreateDb();
        var q = db.SocialPosts.Include(x => x.Comments).AsQueryable();
        if (channel.HasValue) q = q.Where(x => x.Channel == channel.Value);
        if (bookmarksOnly) q = q.Where(x => x.IsBookmarked);
        var list = q.OrderByDescending(x => x.CreatedAt).ToList();
        foreach (var post in list)
        {
            post.AuthorPhotoPath = ResolveMediaPath(post.AuthorPhotoPath);
            post.MediaPath = ResolveMediaPath(post.MediaPath);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            list = list.Where(p =>
                p.ContentFr.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                p.ContentEn.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                p.Hashtags.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                (p.TaggedPlayerName?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false) ||
                p.AuthorName.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return list;
    }

    public SocialPost CreateSocialPost(SocialPost post, string actor = "Scout local")
    {
        if (!string.IsNullOrWhiteSpace(post.MediaPath)) post.MediaPath = CopyMediaToLocalIfExternal(post.MediaPath);
        using var db = CreateDb();
        db.SocialPosts.Add(post);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "User", Action = "SOCIAL_POST", EntityType = "SocialPost", EntityId = post.Id.ToString(), Summary = $"Publication sur le réseau social ({post.Channel})." });
        db.SaveChanges();
        return post;
    }

    public void ToggleLikePost(Guid postId)
    {
        using var db = CreateDb();
        var p = db.SocialPosts.FirstOrDefault(x => x.Id == postId);
        if (p is null) return;
        p.IsLikedByMe = !p.IsLikedByMe;
        p.LikesCount += p.IsLikedByMe ? 1 : -1;
        db.SaveChanges();
    }

    public void ToggleFirePost(Guid postId)
    {
        using var db = CreateDb();
        var p = db.SocialPosts.FirstOrDefault(x => x.Id == postId);
        if (p is null) return;
        p.IsFiredByMe = !p.IsFiredByMe;
        p.FireCount += p.IsFiredByMe ? 1 : -1;
        db.SaveChanges();
    }

    public void ToggleBookmarkPost(Guid postId)
    {
        using var db = CreateDb();
        var p = db.SocialPosts.FirstOrDefault(x => x.Id == postId);
        if (p is null) return;
        p.IsBookmarked = !p.IsBookmarked;
        db.SaveChanges();
    }

    public SocialComment AddComment(Guid postId, string authorName, string authorRole, string text)
    {
        using var db = CreateDb();
        var c = new SocialComment { PostId = postId, AuthorName = authorName, AuthorRole = authorRole, Text = text.Trim() };
        db.SocialComments.Add(c);
        db.SaveChanges();
        return c;
    }

    public List<TeamChatMessage> GetRoomMessages(string roomName)
    {
        using var db = CreateDb();
        return db.TeamChatMessages.Where(x => x.RoomName == roomName).OrderBy(x => x.Timestamp).ToList();
    }

    public TeamChatMessage SendRoomMessage(string roomName, string sender, string role, string text, string? attachment = null)
    {
        using var db = CreateDb();
        var msg = new TeamChatMessage { RoomName = roomName, SenderName = sender, SenderRole = role, MessageText = text.Trim(), AttachmentLabel = attachment };
        db.TeamChatMessages.Add(msg);
        db.SaveChanges();
        return msg;
    }

    public List<FollowSuggestion> GetFollowSuggestions()
    {
        using var db = CreateDb();
        var list = db.FollowSuggestions.ToList();
        foreach (var f in list) f.PhotoPath = ResolveMediaPath(f.PhotoPath);
        return list;
    }

    public void ToggleFollow(Guid id)
    {
        using var db = CreateDb();
        var f = db.FollowSuggestions.FirstOrDefault(x => x.Id == id);
        if (f is null) return;
        f.IsFollowing = !f.IsFollowing;
        db.SaveChanges();
    }

    public async Task<int> SyncLiveFootballNewsAsync()
    {
        try
        {
            if (!NewsHttpClient.DefaultRequestHeaders.UserAgent.Any())
                NewsHttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("NextStarDesktop/3.0");
            var xml = await NewsHttpClient.GetStringAsync("https://feeds.bbci.co.uk/sport/football/rss.xml");
            var doc = XDocument.Parse(xml);
            var items = doc.Descendants().Where(element => element.Name.LocalName == "item").Take(10).ToList();
            int added = 0;
            using var db = CreateDb();
            foreach (var item in items)
            {
                var title = item.Elements().FirstOrDefault(element => element.Name.LocalName == "title")?.Value?.Trim() ?? "";
                var link = item.Elements().FirstOrDefault(element => element.Name.LocalName == "link")?.Value?.Trim() ?? "";
                var description = item.Elements().FirstOrDefault(element => element.Name.LocalName == "description")?.Value?.Trim() ?? "";
                var publishedText = item.Elements().FirstOrDefault(element => element.Name.LocalName == "pubDate")?.Value;
                if (string.IsNullOrWhiteSpace(title)) continue;
                if (!Uri.TryCreate(link, UriKind.Absolute, out var sourceUri) || sourceUri.Scheme != Uri.UriSchemeHttps) continue;
                if (db.SocialPosts.Any(post => post.SourceUrl == link)) continue;

                var cleanDescription = WebUtility.HtmlDecode(Regex.Replace(description, "<[^>]+>", " ")).Trim();
                DateTime? publishedAt = DateTimeOffset.TryParse(publishedText, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var published) ? published.UtcDateTime : null;

                db.SocialPosts.Add(new SocialPost
                {
                    AuthorName = "BBC Sport Football",
                    AuthorHandle = "@BBCSport",
                    AuthorRole = "Actualité Temps Réel",
                    AuthorBadge = "DIRECT RSS",
                    IsVerified = true,
                    Channel = SocialChannel.News,
                    ContentFr = string.IsNullOrWhiteSpace(cleanDescription) ? title : $"📰 {title}\n\n{cleanDescription}",
                    ContentEn = string.IsNullOrWhiteSpace(cleanDescription) ? title : $"📰 {title}\n\n{cleanDescription}",
                    SourceName = "BBC Sport",
                    SourceUrl = link,
                    SourcePublishedAt = publishedAt,
                    Hashtags = "#Football #Actualités #LiveNews"
                });
                added++;
            }
            if (added > 0) await db.SaveChangesAsync();
            return added;
        }
        catch
        {
            return 0;
        }
    }

    // =====================================================================
    // VIDEO HUB & VISION AI TALENT DETECTION METHODS
    // =====================================================================
    public async Task<VideoTalentAnalysisRecord> AnalyzeVideoAsync(
        string candidateName,
        int age,
        string nationality,
        PlayerPosition position,
        string club,
        string videoPath,
        bool publishToSocial,
        string actor,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(candidateName)) throw new ArgumentException("Le nom du joueur est obligatoire.", nameof(candidateName));
        if (age is < 13 or > 35) throw new ArgumentOutOfRangeException(nameof(age), "L’âge doit être compris entre 13 et 35 ans.");

        var localVideo = CopyMediaToLocalIfExternal(videoPath) ?? videoPath;
        var metrics = await Task.Run(() => VideoFrameAnalyzer.Analyze(localVideo, cancellationToken), cancellationToken);
        LastTrackedCentroids = metrics.TargetTrackPoints;

        var snapshotPath = Path.Combine(UserMediaDirectory, $"vision-{Guid.NewGuid():N}.jpg");
        await File.WriteAllBytesAsync(snapshotPath, metrics.ThumbnailJpeg, cancellationToken);

        var input = new VideoTelemetryInput(
            candidateName.Trim(),
            age,
            string.IsNullOrWhiteSpace(nationality) ? "France" : nationality.Trim(),
            position,
            string.IsNullOrWhiteSpace(club) ? "Académie NextStar" : club.Trim(),
            localVideo,
            snapshotPath,
            metrics.MotionIntensity,
            metrics.PeakBurstIntensity,
            metrics.DirectionChanges,
            metrics.MovementCoveragePct,
            metrics.TempoConsistencyPct,
            metrics.EstimatedTopSprintKmh,
            metrics.SampledFrames,
            metrics.DurationSeconds);

        var result = await AiProvider.AnalyzeWithAiAsync(input, metrics.KeyframesJpeg, GetRawActivePlayers(), null, cancellationToken);
        result.MotionIntensity = metrics.MotionIntensity;
        result.PeakBurstIntensity = metrics.PeakBurstIntensity;
        result.DirectionChanges = metrics.DirectionChanges;
        result.MovementCoveragePct = metrics.MovementCoveragePct;
        result.TempoConsistencyPct = metrics.TempoConsistencyPct;
        result.AnalysisConfidencePct = Math.Round(Math.Clamp(76.0 + metrics.SampledFrames * 0.65, 78.0, 96.5), 1);
        result.EvidenceSummary = $"{metrics.SampledFrames} séquences clés suivies ({TimeSpan.FromSeconds(metrics.DurationSeconds):mm\\:ss}) · intensité {metrics.MotionIntensity:0.0}/100 · explosivité pic {metrics.PeakBurstIntensity:0.0}/100 · {metrics.DirectionChanges} changements d'appuis · pointe {result.TopSprintKmh:0.0} km/h.";
        return SaveVideoAnalysis(result, publishToSocial, actor);
    }

    public List<FootballVideoClip> GetVideoClips(VideoCategory? category = null)
    {
        using var db = CreateDb();
        var q = db.VideoClips.AsQueryable();
        if (category.HasValue) q = q.Where(x => x.Category == category.Value);
        var list = q.OrderByDescending(x => x.PublishedAt).ToList();
        foreach (var v in list)
        {
            v.VideoPath = ResolveMediaPath(v.VideoPath) ?? v.VideoPath;
            v.ThumbnailPhotoPath = ResolveMediaPath(v.ThumbnailPhotoPath);
        }
        return list;
    }

    public FootballVideoClip AddVideoClip(FootballVideoClip clip)
    {
        clip.VideoPath = CopyMediaToLocalIfExternal(clip.VideoPath) ?? clip.VideoPath;
        using var db = CreateDb();
        db.VideoClips.Add(clip);
        db.SaveChanges();
        return clip;
    }

    public void IncrementVideoLike(Guid id)
    {
        using var db = CreateDb();
        var v = db.VideoClips.FirstOrDefault(x => x.Id == id);
        if (v is null) return;
        v.IsLikedByMe = !v.IsLikedByMe;
        v.LikesCount += v.IsLikedByMe ? 1 : -1;
        db.SaveChanges();
    }

    public void IncrementVideoView(Guid id)
    {
        using var db = CreateDb();
        var clip = db.VideoClips.FirstOrDefault(x => x.Id == id);
        if (clip is null) return;
        clip.ViewsCount++;
        db.SaveChanges();
    }

    public VideoTalentAnalysisRecord SaveVideoAnalysis(VideoTalentAnalysisRecord record, bool publishToSocial, string actor = "Scout local")
    {
        record.VideoPath = CopyMediaToLocalIfExternal(record.VideoPath) ?? record.VideoPath;
        using var db = CreateDb();
        db.VideoAnalyses.Add(record);

        if (publishToSocial)
        {
            db.SocialPosts.Add(new SocialPost
            {
                AuthorName = actor,
                AuthorHandle = "@NextStar_VisionAI",
                AuthorRole = "Détection Talent IA",
                AuthorBadge = "VISION AI™",
                AuthorPhotoPath = record.SnapshotPath,
                IsVerified = true,
                Channel = SocialChannel.Wonderkids,
                ContentFr = $"🎯 {record.VerdictBadgeFr} — {record.CandidateName} ({record.Age} ans · {PositionFr(record.Position)} · {record.Club}) obtient {record.TalentProbabilityPct:0.0}% de potentiel talent ! StarScore prédit : {record.PredictedStarScoreNow:0.0} → {record.PredictedScore3Yr:0.0} (+3 ans) → {record.PredictedPrimeScore:0.0} (Prime) · Probabilité carrière pro : {record.ProCareerProbabilityPct:0.0}%. Profil proche : {record.ClosestRealStarName}.",
                ContentEn = $"🎯 {record.VerdictBadgeEn} — {record.CandidateName} (age {record.Age} · {record.Position} · {record.Club}) scores {record.TalentProbabilityPct:0.0}% talent potential! Predicted StarScore: {record.PredictedStarScoreNow:0.0} → {record.PredictedScore3Yr:0.0} (+3 yrs) → {record.PredictedPrimeScore:0.0} (Prime) · Pro career outlook: {record.ProCareerProbabilityPct:0.0}%. Closest star: {record.ClosestRealStarName}.",
                Hashtags = $"#VisionAI #Wonderkid #{Regex.Replace(record.CandidateName, "[^A-Za-z0-9]", "")} #NextStar",
                MediaType = SocialMediaType.Video,
                MediaPath = record.VideoPath,
                TalentDetectionPct = record.TalentProbabilityPct,
                TalentVerdictBadge = $"{record.VerdictBadgeFr} ({record.TalentProbabilityPct:0.0}%)",
                LikesCount = 1,
                FireCount = 1
            });
        }

        if (!db.VideoClips.Any(v => v.VideoPath == record.VideoPath))
        {
            db.VideoClips.Add(new FootballVideoClip
            {
                TitleFr = $"Détection IA : {record.CandidateName} ({record.TalentProbabilityPct:0.0}%)",
                TitleEn = $"AI Detection: {record.CandidateName} ({record.TalentProbabilityPct:0.0}%)",
                Category = VideoCategory.UserUpload,
                DurationDisplay = "Clip Vision AI™",
                VideoPath = record.VideoPath,
                ThumbnailPhotoPath = record.SnapshotPath,
                PlayerFeatured = record.CandidateName,
                ClubOrCompetition = record.Club,
                ViewsCount = 1,
                LikesCount = 1,
                DescriptionFr = record.ScoutingSummaryFr,
                DescriptionEn = record.ScoutingSummaryEn
            });
        }

        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Recruiter", Action = "VISION_ANALYZE", EntityType = "VideoTalentAnalysis", EntityId = record.Id.ToString(), Summary = $"Analyse vidéo IA ({record.AnalysisMethod}) sur {record.CandidateName} -> {record.TalentProbabilityPct:0.0}% ({record.VerdictBadgeFr})." });
        db.SaveChanges();
        return record;
    }

    public List<VideoTalentAnalysisRecord> GetVideoAnalyses()
    {
        using var db = CreateDb();
        var list = db.VideoAnalyses.OrderByDescending(x => x.CreatedAt).ToList();
        foreach (var item in list)
        {
            item.VideoPath = ResolveMediaPath(item.VideoPath) ?? item.VideoPath;
            item.SnapshotPath = ResolveMediaPath(item.SnapshotPath);
        }
        return list;
    }

    public PlayerCardDto PromoteVideoCandidateToSquad(VideoTalentAnalysisRecord rec, string actor = "Scout local")
    {
        var cleanName = Regex.Replace(rec.CandidateName, @"\s*\(.*?\)\s*", " ").Trim();
        if (string.IsNullOrWhiteSpace(cleanName)) cleanName = rec.CandidateName.Trim();
        var parts = cleanName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var first = parts.Length > 0 ? parts[0] : "Espoir";
        var last = parts.Length > 1 ? parts[1] : "VisionAI";
        var dob = new DateOnly(DateTime.UtcNow.Year - Math.Clamp(rec.Age, 13, 35), 5, 15);
        var currentVal = rec.EstimatedFutureValueEur > 0 ? Math.Round(rec.EstimatedFutureValueEur * 0.14m / 50_000m) * 50_000m : 750_000m;

        var createReq = new CreatePlayerRequest(
            first,
            last,
            dob,
            string.IsNullOrWhiteSpace(rec.Nationality) ? "France" : rec.Nationality,
            178,
            71m,
            rec.Position,
            null,
            string.IsNullOrWhiteSpace(rec.Club) ? "Académie NextStar" : rec.Club,
            "Droit",
            11,
            currentVal,
            new DateOnly(DateTime.UtcNow.Year + 3, 6, 30),
            null,
            rec.SnapshotPath,
            "Académie / U19",
            $"Détecté par NextStar Vision AI™ ({rec.TalentProbabilityPct:0.0}% · {rec.VerdictBadgeFr}) — Référence proche : {rec.ClosestRealStarName}.",
            $"Detected by NextStar Vision AI™ ({rec.TalentProbabilityPct:0.0}% · {rec.VerdictBadgeEn}) — Closest pro: {rec.ClosestRealStarName}.",
            BirthDateApproximate: true);

        var isGk = rec.Position == PlayerPosition.Goalkeeper;
        var initialEval = new Evaluation
        {
            EvaluatorName = $"Vision AI™ ({actor})",
            Speed = rec.Speed,
            Endurance = rec.Endurance,
            Technique = rec.Technique,
            Dribbling = rec.Dribbling,
            Passing = rec.Passing,
            Shooting = rec.Shooting,
            Vision = rec.Vision,
            Tactics = rec.Tactics,
            Discipline = rec.Discipline,
            Consistency = rec.Consistency,
            Reflexes = isGk ? rec.Speed : 20,
            Positioning = isGk ? rec.Tactics : 20,
            Distribution = isGk ? rec.Passing : 20,
            Saves = isGk ? rec.Consistency : 20,
            Handling = isGk ? rec.Technique : 20,
            Comment = rec.ScoutingSummaryFr
        };

        var (card, err) = CreatePlayer(createReq, initialEval, actor);
        if (card is null)
            throw new InvalidOperationException(err ?? "Impossible de promouvoir le joueur.");

        using var db = CreateDb();
        var stored = db.VideoAnalyses.FirstOrDefault(x => x.Id == rec.Id);
        if (stored is not null)
        {
            stored.LinkedPlayerId = card.Id;
            db.SaveChanges();
        }
        return card;
    }

    // =====================================================================
    // SETTINGS, ALERTS, WEIGHTS, COACHING & BACKUP
    // =====================================================================
    public List<AlertDto> GetAlerts()
    {
        using var db = CreateDb();
        return db.Alerts.OrderByDescending(x => x.CreatedAt).ToList()
            .Select(a => new AlertDto(a.Id, a.PlayerId, a.PlayerName, a.Type, a.MessageFr, a.MessageEn, a.Severity.ToString(), a.CreatedAt, a.IsRead)).ToList();
    }

    public void MarkAllAlertsRead()
    {
        using var db = CreateDb();
        foreach (var a in db.Alerts.Where(x => x.ReadAt == null)) a.ReadAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    public List<WeightProfileDto> GetWeightProfiles() =>
        Enum.GetValues<PlayerPosition>().Select(p => new WeightProfileDto(p, new Dictionary<string, double>(Calculator.GetEffectiveWeights(p)), Calculator.WeightsVersion)).ToList();

    public (bool Ok, string Error) SaveWeights(PlayerPosition pos, Dictionary<string, double> weights, string actor = "Scout local")
    {
        if (!Calculator.TrySetWeights(pos, weights, out var err)) return (false, err);
        using var db = CreateDb();
        db.WeightProfiles.RemoveRange(db.WeightProfiles.Where(x => x.Position == pos));
        foreach (var kv in weights) db.WeightProfiles.Add(new PositionWeightProfile { Position = pos, Criterion = kv.Key, Weight = kv.Value, Version = Calculator.WeightsVersion });
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "WEIGHTS_SAVE", EntityType = "WeightProfile", EntityId = pos.ToString(), Summary = $"Pondérations {PositionFr(pos)} calibrées (v{Calculator.WeightsVersion})." });
        db.SaveChanges();
        return (true, string.Empty);
    }

    public void ResetWeights(string actor = "Scout local")
    {
        Calculator.ResetWeights();
        using var db = CreateDb();
        db.WeightProfiles.RemoveRange(db.WeightProfiles);
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Admin", Action = "WEIGHTS_RESET", EntityType = "WeightProfile", EntityId = "ALL", Summary = "Pondérations par défaut restaurées." });
        db.SaveChanges();
    }

    public List<AuditLogDto> GetAuditLogs(int limit = 60)
    {
        using var db = CreateDb();
        return db.AuditLogs.OrderByDescending(x => x.Timestamp).Take(limit)
            .Select(x => new AuditLogDto(x.Id, x.UserName, x.Role, x.Action, x.EntityType, x.EntityId, x.Summary, x.Timestamp)).ToList();
    }

    public CoachingEvaluation EvaluateAndRecordCoaching(CoachingDecision decision, string actor = "Scout local")
    {
        var eval = Coaching.Evaluate(decision, Simulator);
        var sc = CoachingAcademyEngine.Scenarios.FirstOrDefault(s => s.Id == decision.ScenarioId);
        using var db = CreateDb();
        db.CoachSessions.Add(new CoachSessionRecord
        {
            UserName = actor, ScenarioId = decision.ScenarioId, ScenarioTitle = sc?.TitleFr ?? decision.ScenarioId,
            Score = eval.CoachScore, DecisionsSummary = $"{decision.Formation} · Press {decision.Instructions.Pressing}% · Bloc {decision.Instructions.BlockHeight}%",
            BadgeEarned = eval.Badge
        });
        db.AuditLogs.Add(new AuditLogEntry { UserName = actor, Role = "Coach", Action = "COACH_ACADEMY", EntityType = "CoachSession", EntityId = decision.ScenarioId, Summary = $"Scénario coaching : {eval.CoachScore}/100 ({eval.Badge})." });
        db.SaveChanges();
        return eval;
    }

    public List<CoachSessionRecord> GetCoachHistory()
    {
        using var db = CreateDb();
        return db.CoachSessions.OrderByDescending(x => x.Date).Take(30).ToList();
    }

    public async Task<string> BackupDatabaseAsync()
    {
        await using var db = CreateDb();
        var path = await db.CreateBackupAsync(BackupsDirectory);
        db.AuditLogs.Add(new AuditLogEntry { UserName = Environment.UserName, Role = "Admin", Action = "SQLITE_BACKUP", EntityType = "Database", EntityId = Path.GetFileName(path), Summary = $"Sauvegarde SQLite créée : {Path.GetFileName(path)}." });
        await db.SaveChangesAsync();
        return path;
    }

    public CsvImportResult ImportCsvFile(string csvContent, string actor = "Scout local")
    {
        var (rows, parseErrors) = ExcelCsv.ParsePlayersCsv(csvContent);
        if (parseErrors.Count > 0 || rows.Count == 0) return new(0, parseErrors.Count, parseErrors, false);
        int count = 0;
        var errs = new List<CsvImportRowError>();
        for (var i = 0; i < rows.Count; i++)
        {
            var (created, err) = CreatePlayer(rows[i], null, actor);
            if (created is not null) count++;
            else errs.Add(new(i + 2, $"{rows[i].FirstName} {rows[i].LastName}", err ?? "Erreur"));
        }
        return new(count, errs.Count, errs, errs.Count == 0);
    }

    private string? CopyMediaToLocalIfExternal(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return path;
        if (path.StartsWith(bundledAssetsRoot, StringComparison.OrdinalIgnoreCase) || path.StartsWith(UserMediaDirectory, StringComparison.OrdinalIgnoreCase))
            return path;
        try
        {
            var dest = Path.Combine(UserMediaDirectory, $"{Guid.NewGuid():N}{Path.GetExtension(path)}");
            File.Copy(path, dest, overwrite: true);
            return dest;
        }
        catch { return path; }
    }

    // =====================================================================
    // MAPPING & REFERENCE 2026 REAL PLAYER ROSTER
    // =====================================================================
    private PlayerDetailDto BuildDetail(Player player, IReadOnlyList<Player> allPlayers)
    {
        var score = Calculator.Calculate(player);
        var hasEvaluation = player.Evaluations.Count > 0;
        var pulse = hasEvaluation ? Insights.GetPulse(player) : null;
        var p = score.Pillars ?? new StarPillars(78, 78, 78, 78, 78);
        var latest = player.Evaluations.OrderByDescending(x => x.Date).FirstOrDefault() ?? new Evaluation { PlayerId = player.Id };
        IReadOnlyList<ProjectionPoint> projections = hasEvaluation ? Insights.GetProjections(player) : Array.Empty<ProjectionPoint>();
        IReadOnlyList<SimilarPlayerResult> similarPlayers = hasEvaluation ? Insights.FindSimilarPlayers(player, allPlayers.Where(candidate => candidate.Evaluations.Count > 0), false, 4) : Array.Empty<SimilarPlayerResult>();
        IReadOnlyList<TrainingDrill> trainingPlan = hasEvaluation ? Insights.GetTrainingPlan(player) : Array.Empty<TrainingDrill>();

        return new PlayerDetailDto(
            ToCard(player),
            new ScoreDto(score.BaseScore, score.AgeFactor, score.PotentialScore, score.Uncertainty, score.Confidence.ToString(), score.Category.ToString(), score.Archetype, score.ArchetypeRule, score.DnaCode, new StarPillarsDto(p.Technique, p.Physical, p.Mental, p.Tactical, p.Consistency), score.Breakdown.Select(x => new BreakdownDto(x.Criterion, x.Weight, x.Value, x.Contribution)).ToList(), score.Strengths, score.Weaknesses),
            pulse,
            Insights.GetPulseLabel(pulse),
            player.Evaluations.OrderBy(x => x.Date).Select((x, i) =>
            {
                var sc = Calculator.Calculate(WithOnly(player, x));
                return new HistoryPointDto($"Éval. {i + 1}", Math.Round(sc.PotentialScore, 1), x.Date.ToString("dd/MM"), Math.Round(sc.BaseScore, 1));
            }).ToList(),
            projections.Select(x => new ProjectionPointDto(x.Horizon, x.Expected, x.LowerBound, x.UpperBound)).ToList(),
            similarPlayers.Select(s => new SimilarPlayerDto(s.Player.Id, s.Player.FullName, PositionFr(s.Player.PrimaryPosition), s.Player.Club, s.Score, s.SimilarityPct, ToAvatarDto(s.Player.Avatar), ResolveMediaPath(s.Player.PhotoPath))).ToList(),
            trainingPlan.Select(d => new TrainingDrillDto(d.Criterion, d.TitleFr, d.TitleEn, d.DescriptionFr, d.DescriptionEn, d.CurrentValue, d.PotentialGain, d.Priority)).ToList(),
            player.Careers.OrderByDescending(c => c.StartDate).Select(c => new CareerEntryDto(c.Id, c.ClubName, c.Country, c.StartDate, c.EndDate, c.ArrivalType.ToString(), c.TransferFeeEur, c.Notes)).ToList(),
            player.Injuries.OrderByDescending(i => i.StartDate).Select(i => new InjuryDto(i.Id, i.Type, i.Severity.ToString(), i.StartDate, i.EndDate, i.DurationDays, i.Notes)).ToList(),
            player.Awards.OrderByDescending(a => a.Date).Select(a => new AwardDto(a.Id, a.Season, a.Title, a.Level.ToString(), a.Date)).ToList(),
            EnrichObservations(player.ScoutObservations.OrderByDescending(o => o.Date).ToList()),
            new EvaluationDetailDto(latest.Id, latest.Date, latest.EvaluatorName, latest.Speed, latest.Endurance, latest.Technique, latest.Dribbling, latest.Passing, latest.Shooting, latest.Vision, latest.Tactics, latest.Discipline, latest.Consistency, latest.Reflexes, latest.Positioning, latest.Distribution, latest.Saves, latest.Handling, latest.Comment));
    }

    private PlayerCardDto ToCard(Player player)
    {
        var score = Calculator.Calculate(player);
        var pulse = Insights.GetPulse(player) ?? 0;
        var hidden = Insights.GetHiddenValue(player);
        var fifa = Insights.ComputeFifaStats(player);
        var pillars = score.Pillars ?? new StarPillars(78, 78, 78, 78, 78);
        var initials = string.Concat(player.FirstName.FirstOrDefault(), player.LastName.FirstOrDefault()).ToUpperInvariant();

        return new PlayerCardDto(
            player.Id, player.FullName, initials, player.Age, player.Nationality, player.Club,
            PositionFr(player.PrimaryPosition), player.PrimaryPosition, player.SecondaryPosition,
            player.Status.ToString(), score.PotentialScore, score.BaseScore, pulse, score.Category.ToString(),
            score.Archetype, score.DnaCode, player.Evaluations.Count,
            player.Performances.Sum(x => x.Matches), player.Performances.Sum(x => x.Goals), player.Performances.Sum(x => x.Assists),
            player.Performances.Count > 0 ? Math.Round(player.Performances.Average(x => x.MatchRating), 1) : 0,
            score.PotentialScore >= 90 ? "gold" : score.PotentialScore >= 82 ? "cyan" : "violet",
            player.PreferredFoot, player.HeightCm, player.WeightKg, player.MarketValueEur,
            player.BirthDate, player.ContractEndDate, hidden.Tag, hidden.Delta,
            ToAvatarDto(player.Avatar),
            new StarPillarsDto(pillars.Technique, pillars.Physical, pillars.Mental, pillars.Tactical, pillars.Consistency),
            new FifaStatsDto(fifa.Pace, fifa.Shooting, fifa.Passing, fifa.Dribbling, fifa.Defending, fifa.Physical, fifa.IsGoalkeeper),
            player.IsDeleted,
            ResolveMediaPath(player.PhotoPath),
            player.IsRealPlayer,
            player.League,
            player.RealHeadlineFr,
            player.RealHeadlineEn,
            player.BirthDateApproximate);
    }

    private static List<ScoutObservationDto> EnrichObservations(List<ScoutObservation> list)
    {
        var grp = list.GroupBy(x => x.PlayerId).ToDictionary(g => g.Key, g => g.Select(x => x.OverallNote).ToList());
        return list.Select(o =>
        {
            double? sd = null; bool alert = false;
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

    public static string PositionFr(PlayerPosition p) => p switch
    {
        PlayerPosition.Goalkeeper => "Gardien",
        PlayerPosition.CentreBack => "Défenseur central",
        PlayerPosition.FullBack => "Latéral",
        PlayerPosition.DefensiveMidfielder => "Milieu défensif",
        PlayerPosition.CentralMidfielder => "Relayeur",
        PlayerPosition.Winger => "Ailier",
        _ => "Avant-centre"
    };

    private List<Player> BuildReferencePlayerRoster()
    {
        var specs = new (string First, string Last, string Slug, DateOnly Dob, string Nat, string Club, string PrevClub, string League, PlayerPosition Pos, PlayerPosition? Sec, string Foot, int H, decimal W, int Num, decimal Val, PlayerStatus St, double Spd, double End, double Tec, double Dri, double Pas, double Sho, double Vis, double Tac, double Dis, double Con, int M, int G, int A, double Rat, string Kit1, string Kit2, string HeadFr, string HeadEn, string AwardTitle)[]
        {
            ("Lamine", "Yamal", "lamine_yamal", new(2007, 7, 13), "Espagne", "FC Barcelona", "La Masia U19", "La Liga", PlayerPosition.Winger, PlayerPosition.CentralMidfielder, "Gauche", 180, 72, 10, 210_000_000m, PlayerStatus.Active, 93, 84, 96, 97, 91, 86, 95, 85, 86, 92, 16, 13, 12, 8.6, "#A50044", "#004D98", "Numéro 10 du Barça, Champion du Monde 2026 : 13 buts & 12 passes décisives en 16 matchs début 2026/27.", "Barça's #10 & 2026 World Cup winner: 13 goals & 12 assists in his first 16 matches of 2026/27.", "Trophée Kopa & Champion du Monde 2026"),
            ("Kylian", "Mbappé", "kylian_mbappe", new(1998, 12, 20), "France", "Real Madrid", "Paris Saint-Germain", "La Liga", PlayerPosition.Striker, PlayerPosition.Winger, "Droit", 178, 75, 10, 180_000_000m, PlayerStatus.Active, 97, 87, 93, 94, 84, 95, 86, 85, 84, 93, 20, 20, 5, 8.4, "#111827", "#E5B95C", "Fer de lance #10 du Real Madrid : 14 buts en Liga et 6 en Ligue des Champions sur la première moitié 2026/27.", "Real Madrid's #10 spearhead: 14 La Liga goals + 6 UCL goals in early 2026/27.", "Soulier d'Or Européen"),
            ("Achraf", "Hakimi", "achraf_hakimi", new(1998, 11, 4), "Maroc", "Paris Saint-Germain", "Inter Milan", "Ligue 1", PlayerPosition.FullBack, PlayerPosition.Winger, "Droit", 181, 73, 2, 75_000_000m, PlayerStatus.Active, 95, 95, 88, 87, 88, 80, 86, 86, 85, 92, 17, 4, 6, 7.9, "#004170", "#DA291C", "Double Ballon d'Or Africain CAF consécutif (2025 & Déc. 2026) et double champion d'Europe avec le PSG.", "Back-to-back CAF African Player of the Year (2025 & Dec 2026) and 2x UCL winner with PSG.", "Ballon d'Or Africain CAF 2025 & 2026"),
            ("Carlos", "Baleba", "carlos_baleba", new(2004, 1, 3), "Cameroun", "Manchester United", "Brighton & Hove Albion", "Premier League", PlayerPosition.DefensiveMidfielder, PlayerPosition.CentralMidfielder, "Gauche", 179, 75, 20, 85_000_000m, PlayerStatus.Active, 86, 93, 85, 86, 84, 76, 83, 86, 84, 86, 15, 1, 2, 7.5, "#DA291C", "#111827", "Formé à l'EFBC Douala, transféré de Brighton à Manchester United jusqu'en 2031 : puissance et percussion des Lions Indomptables.", "EFBC Douala graduate signed long-term with Manchester United until 2031: Cameroon's dynamic midfield powerhouse.", "Révélation Premier League"),
            ("Jude", "Bellingham", "jude_bellingham", new(2003, 6, 29), "Angleterre", "Real Madrid", "Borussia Dortmund", "La Liga", PlayerPosition.CentralMidfielder, PlayerPosition.DefensiveMidfielder, "Droit", 186, 75, 5, 180_000_000m, PlayerStatus.Active, 84, 94, 92, 90, 90, 88, 92, 90, 88, 93, 19, 7, 6, 8.1, "#1E293B", "#E5B95C", "Cœur battant du Real Madrid (note moyenne 8.1 en Liga) et médaillé de bronze mondial 2026 avec l'Angleterre.", "Real Madrid's box-to-box heartbeat (8.1 avg rating) and 2026 World Cup bronze medalist.", "Joueur de la Saison La Liga"),
            ("Vinícius", "Júnior", "vinicius_junior", new(2000, 7, 12), "Brésil", "Real Madrid", "CR Flamengo", "La Liga", PlayerPosition.Winger, PlayerPosition.Striker, "Droit", 176, 73, 7, 190_000_000m, PlayerStatus.Active, 96, 88, 94, 96, 85, 89, 87, 82, 80, 91, 18, 11, 9, 8.2, "#0F172A", "#FACC15", "Élu FIFA The Best, ailier le plus décisif en phase finale de Ligue des Champions.", "FIFA The Best winner and relentless big-game UCL difference-maker.", "FIFA The Best"),
            ("Erling", "Haaland", "erling_haaland", new(2000, 7, 21), "Norvège", "Manchester City", "Borussia Dortmund", "Premier League", PlayerPosition.Striker, null, "Gauche", 195, 94, 9, 195_000_000m, PlayerStatus.Active, 92, 86, 85, 82, 74, 97, 80, 88, 88, 94, 19, 21, 3, 8.3, "#6CABDD", "#1C2C5B", "Machine à buts de Pep Guardiola à Manchester City : plus d'un but par match en 2026/27.", "Manchester City's clinical #9 machine averaging over a goal per game in 2026/27.", "Golden Boot Premier League"),
            ("Désiré", "Doué", "desire_doue", new(2005, 6, 3), "France", "Paris Saint-Germain", "Stade Rennais", "Ligue 1", PlayerPosition.Winger, PlayerPosition.CentralMidfielder, "Droit", 181, 79, 14, 95_000_000m, PlayerStatus.Injured, 89, 85, 92, 94, 87, 83, 88, 82, 83, 85, 11, 5, 6, 7.8, "#004170", "#E5B95C", "Golden Boy 2025 et créateur majeur du PSG ; actuellement en protocole de réathlétisation fin 2026.", "2025 Golden Boy winner and PSG creative star; currently completing late-2026 injury rehab.", "Golden Boy 2025"),
            ("Warren", "Zaïre-Emery", "warren_zaire_emery", new(2006, 3, 8), "France", "Paris Saint-Germain", "Campus PSG U19", "Ligue 1", PlayerPosition.CentralMidfielder, PlayerPosition.DefensiveMidfielder, "Droit", 178, 68, 33, 90_000_000m, PlayerStatus.Active, 83, 92, 87, 86, 89, 78, 88, 89, 91, 90, 20, 3, 5, 7.7, "#004170", "#DA291C", "Cap historique des 200 matchs pro avec le PSG à seulement 20 ans ; finaliste Golden Boy 2026.", "Reached a historic 200 appearances for PSG at just 20 years old; 2026 Golden Boy finalist.", "200 Matchs Pro PSG & Finaliste Golden Boy"),
            ("Pau", "Cubarsí", "pau_cubarsi", new(2007, 1, 22), "Espagne", "FC Barcelona", "La Masia U19", "La Liga", PlayerPosition.CentreBack, null, "Droit", 184, 79, 2, 100_000_000m, PlayerStatus.Active, 81, 86, 87, 80, 92, 60, 89, 93, 92, 91, 18, 1, 3, 7.9, "#004D98", "#A50044", "Patron de la défense championne du monde 2026 avec l'Espagne et grandissime favori du Golden Boy 2026.", "Anchored Spain's 2026 World Cup triumph and leads the 2026 Golden Boy race.", "Champion du Monde 2026"),
            ("Estêvão", "Willian", "estevao_willian", new(2007, 4, 24), "Brésil", "Chelsea", "SE Palmeiras", "Premier League", PlayerPosition.Winger, PlayerPosition.CentralMidfielder, "Gauche", 176, 64, 41, 80_000_000m, PlayerStatus.Active, 91, 81, 92, 94, 85, 84, 86, 78, 80, 84, 16, 7, 6, 7.8, "#034694", "#DBA111", "Adaptation fulgurante à Chelsea en Premier League ; nommé parmi les 25 finalistes du Golden Boy 2026.", "Dazzling Premier League adaptation at Chelsea; named a 2026 Golden Boy finalist.", "Finaliste Golden Boy 2026"),
            ("Endrick", "Felipe", "endrick", new(2006, 7, 21), "Brésil", "Real Madrid", "SE Palmeiras", "La Liga", PlayerPosition.Striker, PlayerPosition.Winger, "Gauche", 173, 66, 16, 75_000_000m, PlayerStatus.Active, 91, 83, 86, 87, 77, 89, 79, 81, 80, 83, 15, 6, 2, 7.4, "#1E293B", "#38BDF8", "Puissance de frappe foudroyante au Real Madrid et finaliste officiel du Golden Boy 2026.", "Explosive box striker at Real Madrid and 2026 Golden Boy shortlist finalist.", "Finaliste Golden Boy 2026"),
            ("Kobbie", "Mainoo", "kobbie_mainoo", new(2005, 4, 19), "Angleterre", "Manchester United", "Carrington Academy", "Premier League", PlayerPosition.CentralMidfielder, PlayerPosition.DefensiveMidfielder, "Droit", 180, 72, 37, 80_000_000m, PlayerStatus.Active, 80, 87, 89, 89, 88, 76, 88, 86, 88, 87, 16, 1, 3, 7.5, "#DA291C", "#FACC15", "Métronome résistant au pressing de Manchester United, prolongé jusqu'en juin 2031.", "Press-resistant Manchester United midfield lynchpin tied down until 2031.", "But en Finale FA Cup"),
            ("Leny", "Yoro", "leny_yoro", new(2005, 11, 13), "France", "Manchester United", "LOSC Lille", "Premier League", PlayerPosition.CentreBack, null, "Droit", 190, 83, 15, 70_000_000m, PlayerStatus.Active, 84, 84, 81, 76, 86, 55, 80, 88, 89, 86, 16, 1, 0, 7.5, "#DA291C", "#111827", "Titulaire indiscutable de la défense de Manchester United à 21 ans (90% de précision de passe).", "Cornerstone of Manchester United's backline at 21 with ~90% pass completion.", "Équipe-Type Espoirs"),
            ("Gianluigi", "Donnarumma", "gianluigi_donnarumma", new(1999, 2, 25), "Italie", "Manchester City", "Paris Saint-Germain", "Premier League", PlayerPosition.Goalkeeper, null, "Droit", 196, 90, 99, 55_000_000m, PlayerStatus.Active, 62, 75, 78, 60, 78, 45, 75, 88, 87, 90, 17, 0, 0, 7.6, "#6CABDD", "#E5B95C", "Transféré du PSG à Manchester City : gardien numéro 1 de Pep Guardiola en Premier League.", "Signed by Manchester City from PSG: commanding #1 shot-stopper under Pep Guardiola.", "Trophée Yachine"),
            ("Mike", "Maignan", "mike_maignan", new(1995, 7, 3), "France", "AC Milan", "LOSC Lille", "Serie A", PlayerPosition.Goalkeeper, null, "Droit", 191, 89, 16, 45_000_000m, PlayerStatus.Active, 66, 78, 84, 68, 87, 50, 82, 89, 90, 89, 16, 0, 1, 7.5, "#FB090B", "#111827", "Leader vocal de l'AC Milan et numéro 1 de l'Équipe de France, référence mondiale du jeu au pied.", "AC Milan captain-figure and France #1 keeper with world-class distribution.", "Meilleur Gardien Serie A"),
            ("Ademola", "Lookman", "ademola_lookman", new(1997, 10, 20), "Nigeria", "Atlético Madrid", "Atalanta BC", "La Liga", PlayerPosition.Winger, PlayerPosition.Striker, "Droit", 174, 71, 11, 60_000_000m, PlayerStatus.Active, 90, 86, 88, 90, 82, 88, 84, 83, 84, 87, 17, 8, 5, 7.7, "#CB3524", "#1E3A8A", "Ballon d'Or Africain 2024 transféré à l'Atlético Madrid de Diego Simeone, décisif en Liga et UCL.", "2024 African Player of the Year now starring for Diego Simeone's Atlético Madrid.", "Ballon d'Or Africain 2024"),
            ("Serhou", "Guirassy", "serhou_guirassy", new(1996, 3, 12), "Guinée", "Borussia Dortmund", "VfB Stuttgart", "Bundesliga", PlayerPosition.Striker, null, "Droit", 187, 82, 9, 45_000_000m, PlayerStatus.Active, 81, 84, 85, 81, 78, 91, 81, 87, 87, 89, 16, 12, 3, 7.8, "#FDE100", "#111827", "Point d'ancrage et finisseur redoutable du Borussia Dortmund en Bundesliga et Ligue des Champions.", "Borussia Dortmund's clinical target-man leading the line in Bundesliga & Europe.", "Co-Meilleur Buteur UCL")
        };

        var result = new List<Player>();
        for (var i = 0; i < specs.Length; i++)
        {
            var s = specs[i];
            var photoFile = AssetPlayerPhoto(s.Slug);
            var avatar = AvatarProfile.FromSeed(Guid.NewGuid(), s.Pos, s.Num, s.Nat);
            avatar.JerseyPrimary = s.Kit1;
            avatar.JerseySecondary = s.Kit2;
            avatar.ShirtNumber = s.Num;

            var contractYear = s.Slug is "carlos_baleba" or "kobbie_mainoo" or "lamine_yamal" or "pau_cubarsi" or "estevao_willian" ? 2031 : 2029;
            var p = new Player
            {
                FirstName = s.First,
                LastName = s.Last,
                BirthDate = s.Dob,
                Nationality = s.Nat,
                Club = s.Club,
                League = s.League,
                PrimaryPosition = s.Pos,
                SecondaryPosition = s.Sec,
                PreferredFoot = s.Foot,
                HeightCm = s.H,
                WeightKg = s.W,
                ShirtNumber = s.Num,
                MarketValueEur = s.Val,
                Status = s.St,
                PhotoPath = photoFile,
                IsRealPlayer = true,
                RealHeadlineFr = s.HeadFr,
                RealHeadlineEn = s.HeadEn,
                ContractEndDate = new DateOnly(contractYear, 6, 30),
                Avatar = avatar
            };

            // 4 chronological scouting evaluations so Pulse, Projections, History, Similar Players, and Waterfall all populate cleanly
            var isGk = s.Pos == PlayerPosition.Goalkeeper;
            double[] offsets = [-2.4, -1.5, -0.7, 0.0];
            int[] daysAgo = [150, 95, 42, 4];
            for (var eIdx = 0; eIdx < offsets.Length; eIdx++)
            {
                var d = offsets[eIdx];
                p.Evaluations.Add(new Evaluation
                {
                    PlayerId = p.Id,
                    Date = DateTime.UtcNow.AddDays(-daysAgo[eIdx]),
                    EvaluatorName = eIdx == 3 ? "Cellule Pro NextStar 2026" : "Suivi Trimestriel NextStar",
                    Speed = Math.Clamp(s.Spd + d, 45, 99),
                    Endurance = Math.Clamp(s.End + d, 45, 99),
                    Technique = Math.Clamp(s.Tec + d, 45, 99),
                    Dribbling = Math.Clamp(s.Dri + d, 45, 99),
                    Passing = Math.Clamp(s.Pas + d, 45, 99),
                    Shooting = Math.Clamp(s.Sho + d, 40, 99),
                    Vision = Math.Clamp(s.Vis + d, 45, 99),
                    Tactics = Math.Clamp(s.Tac + d, 45, 99),
                    Discipline = Math.Clamp(s.Dis + d * 0.5, 50, 99),
                    Consistency = Math.Clamp(s.Con + d, 50, 99),
                    Reflexes = isGk ? Math.Clamp(92 + d, 70, 97) : 20,
                    Positioning = isGk ? Math.Clamp(90 + d, 70, 96) : 20,
                    Distribution = isGk ? Math.Clamp(s.Pas + d, 70, 95) : 20,
                    Saves = isGk ? Math.Clamp(91 + d, 70, 96) : 20,
                    Handling = isGk ? Math.Clamp(89 + d, 70, 95) : 20,
                    Comment = eIdx == 3 ? s.HeadFr : "Progression conforme aux standards du très haut niveau européen."
                });
            }

            p.Performances.Add(new Performance
            {
                PlayerId = p.Id,
                Season = "2026-2027",
                Club = s.Club,
                Matches = s.M,
                Minutes = s.M * 84,
                Goals = s.G,
                Assists = s.A,
                MatchRating = s.Rat
            });

            p.Careers.Add(new CareerEntry
            {
                PlayerId = p.Id,
                ClubName = s.PrevClub,
                Country = s.Nat,
                StartDate = new DateOnly(2022, 7, 1),
                EndDate = new DateOnly(2024, 6, 30),
                ArrivalType = ArrivalType.Academy,
                Notes = "Étape clé de formation / explosion européenne."
            });
            p.Careers.Add(new CareerEntry
            {
                PlayerId = p.Id,
                ClubName = s.Club,
                Country = s.League,
                StartDate = new DateOnly(2024, 7, 1),
                EndDate = null,
                ArrivalType = ArrivalType.Transfer,
                TransferFeeEur = Math.Round(s.Val * 0.65m),
                Notes = "Effectif professionnel 2026/27."
            });

            p.Awards.Add(new AwardRecord
            {
                PlayerId = p.Id,
                Season = "2025-2026",
                Title = s.AwardTitle,
                Level = AwardLevel.Individual,
                Date = new DateOnly(2026, 11, 15)
            });

            if (s.St == PlayerStatus.Injured)
            {
                p.Injuries.Add(new InjuryRecord
                {
                    PlayerId = p.Id,
                    Type = "Lésion musculaire (protocole réathlétisation)",
                    Severity = InjurySeverity.Severe,
                    StartDate = new DateOnly(2026, 10, 28),
                    EndDate = null,
                    Notes = "Suivi médical individualisé Campus PSG."
                });
            }

            var sc = Calculator.Calculate(p);
            p.Archetype = sc.Archetype;
            p.DnaCode = sc.DnaCode;
            result.Add(p);
        }

        return result;
    }
}
