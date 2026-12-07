namespace NextStar.Domain;

public enum PlayerPosition
{
    Goalkeeper,
    CentreBack,
    FullBack,
    DefensiveMidfielder,
    CentralMidfielder,
    Winger,
    Striker
}

public enum PlayerStatus { Active, Injured, Loaned, Archived, Unverified }

public enum PotentialCategory
{
    ToImprove,
    ToDevelop,
    Promising,
    HighPotential,
    Exceptional
}

public enum ConfidenceLevel { Low, Medium, High }

public enum UserRole { Admin, Recruiter, Coach, ReadOnly }

public enum ArrivalType { Academy, Transfer, Loan, Free }

public enum InjurySeverity { Minor, Moderate, Severe }

public enum AwardLevel { Individual, Collective }

public enum AlertSeverity { Info, Warning, Urgent }

public enum ScoutContext { Match, Training, Tournament }

public enum TacticalStyle { Balanced, Possession, HighPress, CounterAttack, DirectPlay }

public enum DifficultyLevel { Easy, Normal, Hard, Legendary }

public enum SocialChannel { General, News, Wonderkids, LockerRoom, Mercato }

public enum SocialMediaType { None, Image, Video, TalentAnalysis }

public enum VideoCategory { YoungTalent, MatchAction, SkillsDemo, FootballNews, UserUpload }

public sealed class AvatarProfile
{
    public string SkinTone { get; set; } = "#D59B6E";
    public string HairStyle { get; set; } = "Fade";
    public string HairColor { get; set; } = "#1E1A18";
    public string FacialHair { get; set; } = "None";
    public string JerseyPrimary { get; set; } = "#0B1F3A";
    public string JerseySecondary { get; set; } = "#1B7F9E";
    public string JerseyPattern { get; set; } = "Stripes";
    public int ShirtNumber { get; set; } = 10;
    public string Expression { get; set; } = "Focused";
    public string Accessory { get; set; } = "None";

    public static readonly string[] SkinTones =
    [
        "#F5D0B5", "#E8B892", "#D59B6E", "#BD7E52", "#9A5E3B", "#7B4628", "#5A321D", "#3F2214"
    ];

    public static readonly string[] HairStyles =
    [
        "Fade", "Afro", "Braids", "Ponytail", "Curly", "Undercut", "Buzz", "Dreadlocks", "Slicked", "Bun", "Wavy", "Locs"
    ];

    public static readonly string[] HairColors =
    [
        "#141214", "#2B1E17", "#4A3122", "#8C5A2B", "#C99A4E", "#7B2D26", "#D9D9E0", "#1B7F9E"
    ];

    public static readonly string[] FacialHairs = ["None", "Stubble", "Goatee", "ShortBeard", "FullBeard"];
    public static readonly string[] JerseyPatterns = ["Solid", "Stripes", "Sash", "Chevron", "Halves", "Constellation"];
    public static readonly string[] Expressions = ["Focused", "Confident", "Determined", "Smile"];
    public static readonly string[] Accessories = ["None", "Headband", "CaptainBand", "SportTape", "Gloves"];

    public static AvatarProfile FromSeed(Guid seed, PlayerPosition position, int number, string? nationality = null)
    {
        var bytes = seed.ToByteArray();
        var hash = BitConverter.ToInt32(bytes, 0) & int.MaxValue;
        var isGk = position == PlayerPosition.Goalkeeper;
        var kitPalette = (hash % 6) switch
        {
            0 => ("#0B1F3A", "#1B7F9E"),
            1 => ("#102E4D", "#E5B95C"),
            2 => ("#134E4A", "#2DD4BF"),
            3 => ("#7F1D1D", "#F59E0B"),
            4 => ("#1E3A8A", "#38BDF8"),
            _ => ("#312E81", "#A78BFA")
        };

        var skinIndex = (nationality?.ToLowerInvariant()) switch
        {
            "sénégal" or "mali" or "cameroun" or "côte d'ivoire" or "nigeria" or "ghana" or "guinée" => 5 + (hash % 3),
            "maroc" or "algérie" or "tunisie" or "brésil" or "colombie" or "mexique" => 2 + (hash % 3),
            "japon" or "corée du sud" => 1 + (hash % 2),
            _ => hash % SkinTones.Length
        };

        return new AvatarProfile
        {
            SkinTone = SkinTones[Math.Clamp(skinIndex, 0, SkinTones.Length - 1)],
            HairStyle = HairStyles[(hash / 7) % HairStyles.Length],
            HairColor = HairColors[(hash / 13) % 5],
            FacialHair = (hash % 5 == 0) ? FacialHairs[(hash / 17) % FacialHairs.Length] : "None",
            JerseyPrimary = isGk ? "#E5B95C" : kitPalette.Item1,
            JerseySecondary = isGk ? "#0B1F3A" : kitPalette.Item2,
            JerseyPattern = JerseyPatterns[(hash / 19) % JerseyPatterns.Length],
            ShirtNumber = number > 0 ? number : (isGk ? 1 : (hash % 29) + 2),
            Expression = Expressions[(hash / 23) % Expressions.Length],
            Accessory = isGk ? "Gloves" : (hash % 7 == 0 ? "Headband" : "None")
        };
    }
}

public sealed class Player
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateOnly BirthDate { get; set; }
    public bool BirthDateApproximate { get; set; }
    public string Nationality { get; set; } = string.Empty;
    public int HeightCm { get; set; }
    public decimal WeightKg { get; set; }
    public PlayerPosition PrimaryPosition { get; set; }
    public PlayerPosition? SecondaryPosition { get; set; }
    public string PreferredFoot { get; set; } = "Droit";
    public string Club { get; set; } = string.Empty;
    public string League { get; set; } = "Top 5 Europe";
    public PlayerStatus Status { get; set; } = PlayerStatus.Unverified;
    public string Archetype { get; set; } = string.Empty;
    public string DnaCode { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public bool IsRealPlayer { get; set; }
    public string RealHeadlineFr { get; set; } = string.Empty;
    public string RealHeadlineEn { get; set; } = string.Empty;
    public int ShirtNumber { get; set; } = 10;
    public DateOnly? ContractEndDate { get; set; }
    public decimal MarketValueEur { get; set; }
    public AvatarProfile Avatar { get; set; } = new();
    public List<Evaluation> Evaluations { get; } = [];
    public List<Performance> Performances { get; } = [];
    public List<CareerEntry> Careers { get; } = [];
    public List<InjuryRecord> Injuries { get; } = [];
    public List<AwardRecord> Awards { get; } = [];
    public List<ScoutObservation> ScoutObservations { get; } = [];
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
    public int Age => BirthDate == default ? 0 : (int)((DateOnly.FromDateTime(DateTime.UtcNow).DayNumber - BirthDate.DayNumber) / 365.2425);
}

public sealed class Evaluation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlayerId { get; init; }
    public Guid EvaluatorId { get; init; }
    public string EvaluatorName { get; set; } = "Scout local";
    public DateTime Date { get; init; } = DateTime.UtcNow;
    public double Speed { get; set; }
    public double Endurance { get; set; }
    public double Technique { get; set; }
    public double Dribbling { get; set; }
    public double Passing { get; set; }
    public double Shooting { get; set; }
    public double Vision { get; set; }
    public double Tactics { get; set; }
    public double Discipline { get; set; }
    public double Consistency { get; set; }
    public double Reflexes { get; set; }
    public double Positioning { get; set; }
    public double Distribution { get; set; }
    public double Saves { get; set; }
    public double Handling { get; set; }
    public string Comment { get; set; } = string.Empty;

    public IReadOnlyDictionary<string, double> Criteria => new Dictionary<string, double>
    {
        ["Vitesse"] = Speed,
        ["Endurance"] = Endurance,
        ["Technique"] = Technique,
        ["Dribble"] = Dribbling,
        ["Passe"] = Passing,
        ["Tir"] = Shooting,
        ["Vision"] = Vision,
        ["Tactique"] = Tactics,
        ["Discipline"] = Discipline,
        ["Régularité"] = Consistency,
        ["Réflexes"] = Reflexes,
        ["Placement"] = Positioning,
        ["Sorties"] = Distribution,
        ["Arrêts"] = Saves,
        ["Jeu au pied"] = Handling
    };
}

public sealed class Performance
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlayerId { get; init; }
    public string Season { get; set; } = "2026-2027";
    public string Club { get; set; } = string.Empty;
    public int Matches { get; set; }
    public int Minutes { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int YellowCards { get; set; }
    public int RedCards { get; set; }
    public double MatchRating { get; set; }
}

public sealed class CareerEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlayerId { get; init; }
    public string ClubName { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public ArrivalType ArrivalType { get; set; } = ArrivalType.Academy;
    public decimal? TransferFeeEur { get; set; }
    public string Notes { get; set; } = string.Empty;
}

public sealed class InjuryRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlayerId { get; init; }
    public string Type { get; set; } = string.Empty;
    public InjurySeverity Severity { get; set; } = InjurySeverity.Minor;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Notes { get; set; } = string.Empty;
    public int DurationDays => ((EndDate ?? DateOnly.FromDateTime(DateTime.UtcNow)).DayNumber - StartDate.DayNumber);
}

public sealed class AwardRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlayerId { get; init; }
    public string Season { get; set; } = "2025-2026";
    public string Title { get; set; } = string.Empty;
    public AwardLevel Level { get; set; } = AwardLevel.Individual;
    public DateOnly Date { get; set; }
}

public sealed class ScoutObservation
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PlayerId { get; init; }
    public string PlayerName { get; set; } = string.Empty;
    public string ScoutName { get; set; } = "Scout local";
    public double ScoutWeight { get; set; } = 1.0;
    public DateTime Date { get; init; } = DateTime.UtcNow;
    public ScoutContext Context { get; set; } = ScoutContext.Match;
    public double OverallNote { get; set; } = 8.0;
    public double TechnicalNote { get; set; } = 8.0;
    public double PhysicalNote { get; set; } = 8.0;
    public double TacticalNote { get; set; } = 7.5;
    public double MentalNote { get; set; } = 8.0;
    public string Comment { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
}

public sealed class AlertItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid? PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string MessageFr { get; set; } = string.Empty;
    public string MessageEn { get; set; } = string.Empty;
    public AlertSeverity Severity { get; set; } = AlertSeverity.Warning;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
    public bool IsRead => ReadAt.HasValue;
}

public sealed class AuditLogEntry
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string UserName { get; set; } = "Scout local";
    public string Role { get; set; } = "Admin";
    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

public sealed class PositionWeightProfile
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public PlayerPosition Position { get; set; }
    public string Criterion { get; set; } = string.Empty;
    public double Weight { get; set; }
    public int Version { get; set; } = 1;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class SavedLineup
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Formation { get; set; } = "4-3-3";
    public string PlayersJson { get; set; } = "[]";
    public string InstructionsJson { get; set; } = "{}";
    public double TeamRating { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class CoachSessionRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string UserName { get; set; } = "Scout local";
    public string ScenarioId { get; set; } = string.Empty;
    public string ScenarioTitle { get; set; } = string.Empty;
    public int Score { get; set; }
    public string DecisionsSummary { get; set; } = string.Empty;
    public string BadgeEarned { get; set; } = string.Empty;
    public DateTime Date { get; init; } = DateTime.UtcNow;
}

public sealed class AppUser
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; set; } = UserRole.Admin;
    public string Language { get; set; } = "fr";
    public string Theme { get; set; } = "dark";
    public DateTime? LastLoginAt { get; set; }
}

// =========================================================================
// SOCIAL NETWORK & TEAM LOCKER ROOM ENTITIES (NextStar Pulse Social™)
// =========================================================================
public sealed class SocialPost
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorHandle { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public string AuthorBadge { get; set; } = "Club";
    public string? AuthorPhotoPath { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public DateTime? SourcePublishedAt { get; set; }
    public bool IsVerified { get; set; } = true;
    public SocialChannel Channel { get; set; } = SocialChannel.General;
    public string ContentFr { get; set; } = string.Empty;
    public string ContentEn { get; set; } = string.Empty;
    public string Hashtags { get; set; } = string.Empty;
    public SocialMediaType MediaType { get; set; } = SocialMediaType.None;
    public string? MediaPath { get; set; }
    public Guid? TaggedPlayerId { get; set; }
    public string? TaggedPlayerName { get; set; }
    public double? TalentDetectionPct { get; set; }
    public string? TalentVerdictBadge { get; set; }
    public int LikesCount { get; set; }
    public int FireCount { get; set; }
    public bool IsLikedByMe { get; set; }
    public bool IsFiredByMe { get; set; }
    public bool IsBookmarked { get; set; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
    public List<SocialComment> Comments { get; set; } = [];
}

public sealed class SocialComment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid PostId { get; init; }
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorRole { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

public sealed class TeamChatMessage
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string RoomName { get; set; } = "Vestiaire Pro";
    public string SenderName { get; set; } = string.Empty;
    public string SenderRole { get; set; } = string.Empty;
    public string MessageText { get; set; } = string.Empty;
    public string? AttachmentLabel { get; set; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

public sealed class FollowSuggestion
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Handle { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string SubtitleFr { get; set; } = string.Empty;
    public string SubtitleEn { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public bool IsFollowing { get; set; }
}

// =========================================================================
// FOOTBALL VIDEO HUB & VISION AI TALENT DETECTION ENTITIES
// =========================================================================
public sealed class FootballVideoClip
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string TitleFr { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public VideoCategory Category { get; set; } = VideoCategory.YoungTalent;
    public string DurationDisplay { get; set; } = "0:20";
    public string VideoPath { get; set; } = string.Empty;
    public string? ThumbnailPhotoPath { get; set; }
    public string PlayerFeatured { get; set; } = string.Empty;
    public string ClubOrCompetition { get; set; } = string.Empty;
    public int ViewsCount { get; set; }
    public int LikesCount { get; set; }
    public bool IsLikedByMe { get; set; }
    public string DescriptionFr { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public DateTime PublishedAt { get; init; } = DateTime.UtcNow;
}

public sealed class VideoTalentAnalysisRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string CandidateName { get; set; } = string.Empty;
    public int Age { get; set; } = 17;
    public string Nationality { get; set; } = "Cameroun";
    public PlayerPosition Position { get; set; } = PlayerPosition.Winger;
    public string Club { get; set; } = "Académie NextStar";
    public string VideoPath { get; set; } = string.Empty;
    public string? SnapshotPath { get; set; }
    public double TalentProbabilityPct { get; set; }
    public bool IsRemarkable { get; set; }
    public string VerdictBadgeFr { get; set; } = string.Empty;
    public string VerdictBadgeEn { get; set; } = string.Empty;
    public double PredictedStarScoreNow { get; set; }
    public double PredictedScore1Yr { get; set; }
    public double PredictedScore3Yr { get; set; }
    public double PredictedPrimeScore { get; set; }
    public double ProCareerProbabilityPct { get; set; }
    public decimal EstimatedFutureValueEur { get; set; }
    public string ClosestRealStarName { get; set; } = string.Empty;
    public double ClosestRealStarSimilarityPct { get; set; }
    public string RecommendedLeagues { get; set; } = string.Empty;
    public string ScoutingSummaryFr { get; set; } = string.Empty;
    public string ScoutingSummaryEn { get; set; } = string.Empty;
    public double Speed { get; set; }
    public double Endurance { get; set; }
    public double Technique { get; set; }
    public double Dribbling { get; set; }
    public double Passing { get; set; }
    public double Shooting { get; set; }
    public double Vision { get; set; }
    public double Tactics { get; set; }
    public double Discipline { get; set; }
    public double Consistency { get; set; }
    public double TopSprintKmh { get; set; }
    public int TrackedFrames { get; set; }
    public double MotionIntensity { get; set; }
    public double PeakBurstIntensity { get; set; }
    public int DirectionChanges { get; set; }
    public double MovementCoveragePct { get; set; }
    public double TempoConsistencyPct { get; set; }
    public double AnalysisConfidencePct { get; set; }
    public string AnalysisMethod { get; set; } = string.Empty;
    public string EvidenceSummary { get; set; } = string.Empty;
    public Guid? LinkedPlayerId { get; set; }
    public DateTime CreatedAt { get; init; } = DateTime.UtcNow;
}

public sealed record ScoreBreakdown(string Criterion, double Weight, double Value, double Contribution);

public sealed record StarPillars(
    double Technique,
    double Physical,
    double Mental,
    double Tactical,
    double Consistency);

public sealed record StarScoreResult(
    double BaseScore,
    double AgeFactor,
    double PotentialScore,
    double Uncertainty,
    ConfidenceLevel Confidence,
    PotentialCategory Category,
    string Archetype,
    string DnaCode,
    IReadOnlyList<ScoreBreakdown> Breakdown,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses,
    StarPillars? Pillars = null,
    string ArchetypeRule = "");
