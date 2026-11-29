using NextStar.Domain;

namespace NextStar.Shared;

public sealed record PlayerCardDto(Guid Id, string Name, string Initials, int Age, string Nationality, string Club, string Position, string Status, double Score, double Trend, string Category, string Archetype, string DnaCode, int Evaluations, int Matches, string Accent);
public sealed record DashboardDto(int PlayerCount, int ActiveScouts, double AverageScore, int Alerts, IReadOnlyList<PlayerCardDto> FeaturedPlayers, IReadOnlyList<InsightDto> Insights);
public sealed record InsightDto(string Label, string Value, string Description, string Tone);
public sealed record ScoreDto(double BaseScore, double AgeFactor, double PotentialScore, double Uncertainty, string Confidence, string Category, string Archetype, string DnaCode, IReadOnlyList<BreakdownDto> Breakdown, IReadOnlyList<string> Strengths, IReadOnlyList<string> Weaknesses);
public sealed record BreakdownDto(string Criterion, double Weight, double Value, double Contribution);
public sealed record PlayerDetailDto(PlayerCardDto Player, ScoreDto Score, IReadOnlyList<HistoryPointDto> History);
public sealed record HistoryPointDto(string Label, double Value, string Date);
public sealed record CreatePlayerRequest(string FirstName, string LastName, DateOnly BirthDate, string Nationality, int HeightCm, decimal WeightKg, PlayerPosition PrimaryPosition, PlayerPosition? SecondaryPosition, string Club);
public sealed record CreateEvaluationRequest(double Speed, double Endurance, double Technique, double Dribbling, double Passing, double Shooting, double Vision, double Tactics, double Discipline, double Consistency, string Comment);
public sealed record SimulationRequest(string Formation, int HomeStrength, int AwayStrength, string Style, int Seed);
public sealed record SimulationDto(int HomeGoals, int AwayGoals, int Possession, int Shots, int Chances, int Seed, string Summary, IReadOnlyList<MatchEventDto> Events);
public sealed record MatchEventDto(int Minute, string Team, string Type, string Description);
