using NextStar.Domain;

namespace NextStar.Shared;

public sealed record AvatarDto(
    string SkinTone,
    string HairStyle,
    string HairColor,
    string FacialHair,
    string JerseyPrimary,
    string JerseySecondary,
    string JerseyPattern,
    int ShirtNumber,
    string Expression,
    string Accessory);

public sealed record PlayerCardDto(
    Guid Id,
    string Name,
    string Initials,
    int Age,
    string Nationality,
    string Club,
    string Position,
    PlayerPosition PositionEnum,
    PlayerPosition? SecondaryPositionEnum,
    string Status,
    double Score,
    double BaseScore,
    double Trend,
    string Category,
    string Archetype,
    string DnaCode,
    int Evaluations,
    int Matches,
    int Goals,
    int Assists,
    double MatchRating,
    string Accent,
    string PreferredFoot,
    int HeightCm,
    decimal WeightKg,
    decimal MarketValueEur,
    DateOnly BirthDate,
    DateOnly? ContractEndDate,
    string HiddenValueTag,
    double HiddenValueDelta,
    AvatarDto Avatar,
    StarPillarsDto Pillars,
    FifaStatsDto FifaStats,
    bool IsDeleted = false,
    string? PhotoPath = null,
    bool IsRealPlayer = false,
    string League = "Top 5 Europe",
    string RealHeadlineFr = "",
    string RealHeadlineEn = "",
    bool BirthDateApproximate = false);

public sealed record StarPillarsDto(
    double Technique,
    double Physical,
    double Mental,
    double Tactical,
    double Consistency);

public sealed record FifaStatsDto(
    int Pace,
    int Shooting,
    int Passing,
    int Dribbling,
    int Defending,
    int Physical,
    bool IsGoalkeeper);

public sealed record DashboardDto(
    int PlayerCount,
    int ActiveScouts,
    double AverageScore,
    int Alerts,
    int UrgentAlerts,
    IReadOnlyList<PlayerCardDto> FeaturedPlayers,
    IReadOnlyList<InsightDto> Insights,
    IReadOnlyList<double> WeeklyPulseSeries,
    IReadOnlyList<AlertDto> ActiveAlerts,
    IReadOnlyList<PlayerCardDto> HiddenGems);

public sealed record InsightDto(string Label, string LabelEn, string Value, string Description, string DescriptionEn, string Tone);

public sealed record ScoreDto(
    double BaseScore,
    double AgeFactor,
    double PotentialScore,
    double Uncertainty,
    string Confidence,
    string Category,
    string Archetype,
    string ArchetypeRule,
    string DnaCode,
    StarPillarsDto Pillars,
    IReadOnlyList<BreakdownDto> Breakdown,
    IReadOnlyList<string> Strengths,
    IReadOnlyList<string> Weaknesses);

public sealed record BreakdownDto(string Criterion, double Weight, double Value, double Contribution);

public sealed record HistoryPointDto(string Label, double Value, string Date, double BaseValue = 0);

public sealed record ProjectionPointDto(string Horizon, double Expected, double LowerBound, double UpperBound);

public sealed record SimilarPlayerDto(Guid Id, string Name, string Position, string Club, double Score, double SimilarityPct, AvatarDto Avatar, string? PhotoPath = null);

public sealed record TrainingDrillDto(string Criterion, string TitleFr, string TitleEn, string DescriptionFr, string DescriptionEn, double CurrentValue, double PotentialGain, string Priority);

public sealed record CareerEntryDto(Guid Id, string ClubName, string Country, DateOnly StartDate, DateOnly? EndDate, string ArrivalType, decimal? TransferFeeEur, string Notes);

public sealed record InjuryDto(Guid Id, string Type, string Severity, DateOnly StartDate, DateOnly? EndDate, int DurationDays, string Notes);

public sealed record AwardDto(Guid Id, string Season, string Title, string Level, DateOnly Date);

public sealed record EvaluationDetailDto(
    Guid Id,
    DateTime Date,
    string EvaluatorName,
    double Speed,
    double Endurance,
    double Technique,
    double Dribbling,
    double Passing,
    double Shooting,
    double Vision,
    double Tactics,
    double Discipline,
    double Consistency,
    double Reflexes,
    double Positioning,
    double Distribution,
    double Saves,
    double Handling,
    string Comment);

public sealed record PlayerDetailDto(
    PlayerCardDto Player,
    ScoreDto Score,
    double? PulseSlope,
    string PulseLabel,
    IReadOnlyList<HistoryPointDto> History,
    IReadOnlyList<ProjectionPointDto> Projections,
    IReadOnlyList<SimilarPlayerDto> SimilarPlayers,
    IReadOnlyList<TrainingDrillDto> TrainingPlan,
    IReadOnlyList<CareerEntryDto> Careers,
    IReadOnlyList<InjuryDto> Injuries,
    IReadOnlyList<AwardDto> Awards,
    IReadOnlyList<ScoutObservationDto> Observations,
    EvaluationDetailDto LatestEvaluation);

public sealed record CreatePlayerRequest(
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string Nationality,
    int HeightCm,
    decimal WeightKg,
    PlayerPosition PrimaryPosition,
    PlayerPosition? SecondaryPosition,
    string Club,
    string PreferredFoot = "Droit",
    int ShirtNumber = 10,
    decimal MarketValueEur = 0,
    DateOnly? ContractEndDate = null,
    AvatarDto? Avatar = null,
    string? PhotoPath = null,
    string League = "Académie / Pro",
    string RealHeadlineFr = "",
    string RealHeadlineEn = "",
    bool BirthDateApproximate = false);

public sealed record UpdatePlayerRequest(
    string FirstName,
    string LastName,
    DateOnly BirthDate,
    string Nationality,
    int HeightCm,
    decimal WeightKg,
    PlayerPosition PrimaryPosition,
    PlayerPosition? SecondaryPosition,
    string Club,
    PlayerStatus Status,
    string PreferredFoot,
    int ShirtNumber,
    decimal MarketValueEur,
    DateOnly? ContractEndDate,
    AvatarDto? Avatar,
    string? PhotoPath = null,
    bool BirthDateApproximate = false);

public sealed record DuplicateMatchDto(Guid PlayerId, string FullName, string Club, DateOnly BirthDate, double SimilarityPct);

public sealed record CreateEvaluationRequest(
    double Speed,
    double Endurance,
    double Technique,
    double Dribbling,
    double Passing,
    double Shooting,
    double Vision,
    double Tactics,
    double Discipline,
    double Consistency,
    string Comment,
    double Reflexes = 0,
    double Positioning = 0,
    double Distribution = 0,
    double Saves = 0,
    double Handling = 0,
    string EvaluatorName = "Scout local");

public sealed record CreateCareerEntryRequest(string ClubName, string Country, DateOnly StartDate, DateOnly? EndDate, ArrivalType ArrivalType, decimal? TransferFeeEur, string Notes);
public sealed record CreateInjuryRequest(string Type, InjurySeverity Severity, DateOnly StartDate, DateOnly? EndDate, string Notes);
public sealed record CreateAwardRequest(string Season, string Title, AwardLevel Level, DateOnly Date);

public sealed record ScoutObservationDto(
    Guid Id,
    Guid PlayerId,
    string PlayerName,
    string ScoutName,
    double ScoutWeight,
    DateTime Date,
    string Context,
    double OverallNote,
    double TechnicalNote,
    double PhysicalNote,
    double TacticalNote,
    double MentalNote,
    string Comment,
    string Location,
    bool HasDivergenceAlert = false,
    double? ObserverStdDev = null);

public sealed record CreateScoutObservationRequest(
    Guid PlayerId,
    string ScoutName,
    double ScoutWeight,
    ScoutContext Context,
    double OverallNote,
    double TechnicalNote,
    double PhysicalNote,
    double TacticalNote,
    double MentalNote,
    string Comment,
    string Location);

public sealed record AlertDto(
    Guid Id,
    Guid? PlayerId,
    string PlayerName,
    string Type,
    string MessageFr,
    string MessageEn,
    string Severity,
    DateTime CreatedAt,
    bool IsRead);

public sealed record AuditLogDto(
    Guid Id,
    string UserName,
    string Role,
    string Action,
    string EntityType,
    string EntityId,
    string Summary,
    DateTime Timestamp);

public sealed record WeightProfileDto(
    PlayerPosition Position,
    Dictionary<string, double> Weights,
    int Version);

public sealed record CsvImportRowError(int LineNumber, string RawName, string Error);
public sealed record CsvImportResult(int ImportedCount, int RejectedCount, IReadOnlyList<CsvImportRowError> Errors, bool Committed);
