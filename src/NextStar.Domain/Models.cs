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

public enum PlayerStatus { Active, Injured, Loaned, Archived }

public enum PotentialCategory
{
    ToImprove,
    ToDevelop,
    Promising,
    HighPotential,
    Exceptional
}

public enum ConfidenceLevel { Low, Medium, High }

public sealed class Player
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateOnly BirthDate { get; set; }
    public string Nationality { get; set; } = string.Empty;
    public int HeightCm { get; set; }
    public decimal WeightKg { get; set; }
    public PlayerPosition PrimaryPosition { get; set; }
    public PlayerPosition? SecondaryPosition { get; set; }
    public string PreferredFoot { get; set; } = "Droit";
    public string Club { get; set; } = string.Empty;
    public PlayerStatus Status { get; set; } = PlayerStatus.Active;
    public string Archetype { get; set; } = string.Empty;
    public List<Evaluation> Evaluations { get; } = [];
    public List<Performance> Performances { get; } = [];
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
        ["Vitesse"] = Speed, ["Endurance"] = Endurance, ["Technique"] = Technique,
        ["Dribble"] = Dribbling, ["Passe"] = Passing, ["Tir"] = Shooting,
        ["Vision"] = Vision, ["Tactique"] = Tactics, ["Discipline"] = Discipline,
        ["Régularité"] = Consistency, ["Réflexes"] = Reflexes, ["Placement"] = Positioning,
        ["Sorties"] = Distribution, ["Arrêts"] = Saves, ["Jeu au pied"] = Handling
    };
}

public sealed class Performance
{
    public int Matches { get; set; }
    public int Minutes { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public double MatchRating { get; set; }
}

public sealed record ScoreBreakdown(string Criterion, double Weight, double Value, double Contribution);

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
    IReadOnlyList<string> Weaknesses);
