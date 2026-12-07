using FluentValidation;
using NextStar.Domain;

namespace NextStar.Application.Validation;

public sealed class PlayerValidator : AbstractValidator<Player>
{
    public PlayerValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Nationality).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Club).NotEmpty().MaximumLength(120);
        RuleFor(x => x.HeightCm).Must(value => value == 0 || value is >= 140 and <= 230)
            .WithMessage("La taille doit être comprise entre 140 et 230 cm, ou laissée à 0 si elle est inconnue.");
        RuleFor(x => x.WeightKg).Must(value => value == 0 || value is >= 35 and <= 150)
            .WithMessage("Le poids doit être compris entre 35 et 150 kg, ou laissé à 0 s’il est inconnu.");
        RuleFor(x => x.BirthDate)
            .Must(d => d >= new DateOnly(1980, 1, 1) && d <= DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-8)))
            .WithMessage("La date de naissance doit être comprise entre 1980 et il y a 8 ans.");
    }
}

public sealed class EvaluationValidator : AbstractValidator<Evaluation>
{
    public EvaluationValidator()
    {
        RuleFor(x => x.Speed).InclusiveBetween(0, 100);
        RuleFor(x => x.Endurance).InclusiveBetween(0, 100);
        RuleFor(x => x.Technique).InclusiveBetween(0, 100);
        RuleFor(x => x.Dribbling).InclusiveBetween(0, 100);
        RuleFor(x => x.Passing).InclusiveBetween(0, 100);
        RuleFor(x => x.Shooting).InclusiveBetween(0, 100);
        RuleFor(x => x.Vision).InclusiveBetween(0, 100);
        RuleFor(x => x.Tactics).InclusiveBetween(0, 100);
        RuleFor(x => x.Discipline).InclusiveBetween(0, 100);
        RuleFor(x => x.Consistency).InclusiveBetween(0, 100);
        RuleFor(x => x.Reflexes).InclusiveBetween(0, 100);
        RuleFor(x => x.Positioning).InclusiveBetween(0, 100);
        RuleFor(x => x.Distribution).InclusiveBetween(0, 100);
        RuleFor(x => x.Saves).InclusiveBetween(0, 100);
        RuleFor(x => x.Handling).InclusiveBetween(0, 100);
    }
}

public static class CareerValidator
{
    public static (bool IsValid, string Error) ValidateNoOverlap(IEnumerable<CareerEntry> existing, DateOnly start, DateOnly? end)
    {
        if (end.HasValue && end.Value < start)
            return (false, "La date de départ doit être postérieure ou égale à la date d'arrivée.");

        var effectiveEnd = end ?? DateOnly.MaxValue;
        foreach (var entry in existing)
        {
            var eEnd = entry.EndDate ?? DateOnly.MaxValue;
            if (start < eEnd && entry.StartDate < effectiveEnd)
                return (false, $"Chevauchement détecté avec la période au club {entry.ClubName} ({entry.StartDate:dd/MM/yyyy}).");
        }
        return (true, string.Empty);
    }
}
