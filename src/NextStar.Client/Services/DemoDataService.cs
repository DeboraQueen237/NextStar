using NextStar.Shared;

namespace NextStar.Client.Services;

public sealed class DemoDataService
{
    public DashboardDto Dashboard { get; } = new(128, 24, 78.4, 7,
        [new(Guid.NewGuid(), "Aminata Diallo", "AD", 22, "Sénégal", "AS Dakar", "Ailier", "Active", 92, 2.4, "Exceptionnel", "Feu follet", "WG-SPD-DRI-92", 8, 36, "gold"), new(Guid.NewGuid(), "Léo Martin", "LM", 20, "France", "Lyon Academy", "Relayeur", "Active", 86, 1.8, "HighPotential", "Métronome", "CM-PAS-VIS-86", 6, 28, "cyan"), new(Guid.NewGuid(), "Nora Benali", "NB", 23, "Maroc", "Racing Club", "Défenseur central", "Injured", 81, -.6, "Promising", "Mur défensif", "CB-TAC-CON-81", 5, 32, "violet")],
        [new("Pulse global", "+8.4%", "Progression moyenne sur 6 semaines", "positive"), new("À surveiller", "3 profils", "Pulse en baisse sur trois évaluations", "warning"), new("Valeur cachée", "12 joueurs", "Potentiel sous-exploité détecté", "info")]);

    public List<PlayerCardDto> Players { get; } = [
        new(Guid.NewGuid(), "Aminata Diallo", "AD", 22, "Sénégal", "AS Dakar", "Ailier", "Active", 92, 2.4, "Exceptional", "Feu follet", "WG-SPD-DRI-92", 8, 36, "gold"), new(Guid.NewGuid(), "Léo Martin", "LM", 20, "France", "Lyon Academy", "Relayeur", "Active", 86, 1.8, "HighPotential", "Métronome", "CM-PAS-VIS-86", 6, 28, "cyan"), new(Guid.NewGuid(), "Nora Benali", "NB", 23, "Maroc", "Racing Club", "Défenseur central", "Injured", 81, -.6, "Promising", "Mur défensif", "CB-TAC-CON-81", 5, 32, "violet"), new(Guid.NewGuid(), "Moussa Traoré", "MT", 25, "Mali", "Bamako FC", "Avant-centre", "Active", 78, .9, "Promising", "Renard des surfaces", "ST-SHT-TAC-78", 4, 25, "gold"), new(Guid.NewGuid(), "Inès Robert", "IR", 21, "France", "Montpellier", "Gardienne", "Active", 88, 1.1, "HighPotential", "Gant de fer", "GK-REF-POS-88", 7, 30, "cyan"), new(Guid.NewGuid(), "Chloé Moreau", "CM", 19, "France", "Bordeaux", "Latérale", "Active", 74, 3.2, "Promising", "Profil polyvalent", "FB-STA-SPD-74", 3, 14, "violet")];

    public PlayerDetailDto Detail(PlayerCardDto player) => new(player, new ScoreDto(player.Score - .8, player.Age < 23 ? 1.8 : 0, player.Score, 4.2, "High", player.Category, player.Archetype, player.DnaCode, [new("Vitesse", 20, 91, 18.2), new("Technique", 12, 88, 10.6), new("Dribble", 17, 86, 14.6), new("Vision", 8, 76, 6.1), new("Régularité", 7, 79, 5.5)], ["Vitesse", "Technique", "Dribble"], ["Discipline", "Endurance"]), [new("Éval. 1", player.Score - 8, "12/01"), new("Éval. 2", player.Score - 5, "02/02"), new("Éval. 3", player.Score - 2.5, "18/02"), new("Éval. 4", player.Score, "01/03")]);
}
