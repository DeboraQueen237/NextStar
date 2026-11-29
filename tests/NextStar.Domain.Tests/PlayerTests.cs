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

    [Fact]
    public void Avatar_from_seed_is_deterministic_and_respects_goalkeeper_gloves()
    {
        var id = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var first = AvatarProfile.FromSeed(id, PlayerPosition.Goalkeeper, 1, "France");
        var second = AvatarProfile.FromSeed(id, PlayerPosition.Goalkeeper, 1, "France");

        first.SkinTone.ShouldBe(second.SkinTone);
        first.HairStyle.ShouldBe(second.HairStyle);
        first.Accessory.ShouldBe("Gloves");
        first.ShirtNumber.ShouldBe(1);
    }
}
