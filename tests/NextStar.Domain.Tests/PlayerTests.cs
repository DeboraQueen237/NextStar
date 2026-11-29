using NextStar.Domain;
using Shouldly;

namespace NextStar.Domain.Tests;

public sealed class PlayerTests
{
    [Fact]
    public void Full_name_is_composed_from_first_and_last_name()
    {
        var player = new Player { FirstName = "Aminata", LastName = "Diallo" };
        player.FullName.ShouldBe("Aminata Diallo");
    }

    [Fact]
    public void Evaluation_exposes_all_criteria_for_explanation()
    {
        var evaluation = new Evaluation { Speed = 80, Passing = 75, Reflexes = 90 };
        evaluation.Criteria["Vitesse"].ShouldBe(80);
        evaluation.Criteria["Passe"].ShouldBe(75);
        evaluation.Criteria["Réflexes"].ShouldBe(90);
    }
}
