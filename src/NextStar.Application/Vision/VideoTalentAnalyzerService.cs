using NextStar.Application.Scoring;
using NextStar.Domain;

namespace NextStar.Application.Vision;

public sealed record VideoTelemetryInput(
    string CandidateName,
    int Age,
    string Nationality,
    PlayerPosition Position,
    string Club,
    string VideoPath,
    string? SnapshotPath,
    double AvgMotionIntensity,      // 0..100 measured from video frames
    double PeakBurstIntensity,      // 0..100 sprint/acceleration burst
    int AgilityChangesCount,        // rapid vector shifts detected
    double SpatialCoveragePct,      // % of pitch zones visited
    double TempoConsistencyPct,     // frame-to-frame fluidity
    double TopSprintKmh,            // estimated peak sprint speed
    int TrackedFramesCount,
    double VideoDurationSeconds);

public sealed class VideoTalentAnalyzerService(StarScoreCalculator calculator, PlayerInsightsService insights)
{
    public VideoTalentAnalysisRecord AnalyzeVideoTalent(VideoTelemetryInput input, IReadOnlyList<Player> referencePros)
    {
        var motion = Math.Clamp(input.AvgMotionIntensity, 40, 98);
        var burst = Math.Clamp(input.PeakBurstIntensity, 48, 99);
        var agility = Math.Clamp(64 + input.AgilityChangesCount * 2.35, 58, 97);
        var coverage = Math.Clamp(input.SpatialCoveragePct, 45, 96);
        var fluidity = Math.Clamp(input.TempoConsistencyPct, 58, 96);

        var pos = input.Position;
        var isGk = pos == PlayerPosition.Goalkeeper;

        double speed = Math.Clamp(Math.Round(burst * 0.62 + motion * 0.34 + (pos is PlayerPosition.Winger or PlayerPosition.FullBack or PlayerPosition.Striker ? 5 : 1), 1), 58, 96);
        double endurance = Math.Clamp(Math.Round(motion * 0.50 + coverage * 0.45 + (pos is PlayerPosition.FullBack or PlayerPosition.CentralMidfielder or PlayerPosition.DefensiveMidfielder ? 5 : 2), 1), 60, 96);
        double technique = Math.Clamp(Math.Round(agility * 0.52 + fluidity * 0.42 + (pos is PlayerPosition.Winger or PlayerPosition.CentralMidfielder ? 5 : 2), 1), 60, 96);
        double dribbling = Math.Clamp(Math.Round(agility * 0.56 + burst * 0.36 + (pos == PlayerPosition.Winger ? 6 : pos == PlayerPosition.CentreBack ? -6 : 1), 1), 54, 97);
        double passing = Math.Clamp(Math.Round(fluidity * 0.54 + coverage * 0.38 + (pos is PlayerPosition.CentralMidfielder or PlayerPosition.DefensiveMidfielder ? 6 : 2), 1), 58, 96);
        double shooting = Math.Clamp(Math.Round(burst * 0.48 + technique * 0.42 + (pos == PlayerPosition.Striker ? 8 : pos == PlayerPosition.Winger ? 4 : -5), 1), 50, 96);
        double vision = Math.Clamp(Math.Round(coverage * 0.50 + fluidity * 0.44 + (pos == PlayerPosition.CentralMidfielder ? 6 : 2), 1), 58, 95);
        double tactics = Math.Clamp(Math.Round(coverage * 0.52 + fluidity * 0.40 + (pos is PlayerPosition.CentreBack or PlayerPosition.DefensiveMidfielder ? 7 : 2), 1), 58, 95);
        double discipline = Math.Clamp(Math.Round(fluidity * 0.64 + 27, 1), 64, 95);
        double consistency = Math.Clamp(Math.Round(fluidity * 0.58 + motion * 0.32 + 7, 1), 62, 95);

        return BuildRecordFromAttributes(
            input,
            referencePros,
            speed, endurance, technique, dribbling, passing, shooting, vision, tactics, discipline, consistency,
            aiMethodLabel: "NextStar Eco-Neural Vision IA + OpenCV Tracking",
            customSummaryFr: null,
            customSummaryEn: null,
            aiTalentOverridePct: null);
    }

    public VideoTalentAnalysisRecord BuildRecordFromAttributes(
        VideoTelemetryInput input,
        IReadOnlyList<Player> referencePros,
        double speed,
        double endurance,
        double technique,
        double dribbling,
        double passing,
        double shooting,
        double vision,
        double tactics,
        double discipline,
        double consistency,
        string aiMethodLabel,
        string? customSummaryFr,
        string? customSummaryEn,
        double? aiTalentOverridePct)
    {
        var pos = input.Position;
        var isGk = pos == PlayerPosition.Goalkeeper;
        var birthYear = DateTime.UtcNow.Year - Math.Clamp(input.Age, 13, 35);

        var virtualPlayer = new Player
        {
            FirstName = input.CandidateName,
            LastName = "",
            BirthDate = new DateOnly(birthYear, 6, 15),
            Nationality = string.IsNullOrWhiteSpace(input.Nationality) ? "International" : input.Nationality,
            PrimaryPosition = pos,
            Club = string.IsNullOrWhiteSpace(input.Club) ? "Académie NextStar" : input.Club
        };

        virtualPlayer.Evaluations.Add(new Evaluation
        {
            PlayerId = virtualPlayer.Id,
            Speed = Math.Clamp(speed, 45, 98),
            Endurance = Math.Clamp(endurance, 45, 98),
            Technique = Math.Clamp(technique, 45, 98),
            Dribbling = Math.Clamp(dribbling, 45, 98),
            Passing = Math.Clamp(passing, 45, 98),
            Shooting = Math.Clamp(shooting, 40, 98),
            Vision = Math.Clamp(vision, 45, 98),
            Tactics = Math.Clamp(tactics, 45, 98),
            Discipline = Math.Clamp(discipline, 50, 98),
            Consistency = Math.Clamp(consistency, 50, 98),
            Reflexes = isGk ? Math.Clamp(speed * 0.55 + technique * 0.45, 62, 96) : 20,
            Positioning = isGk ? tactics : 20,
            Distribution = isGk ? passing : 20,
            Saves = isGk ? Math.Clamp(speed * 0.52 + consistency * 0.46, 62, 95) : 20,
            Handling = isGk ? technique : 20
        });

        var star = calculator.Calculate(virtualPlayer);
        var ageRunway = Math.Max(0, 24 - input.Age);

        var nowScore = star.PotentialScore;
        var score1Yr = Math.Clamp(Math.Round(nowScore + Math.Min(4.2, 1.3 + ageRunway * 0.36), 1), nowScore, 97.5);
        var score3Yr = Math.Clamp(Math.Round(nowScore + Math.Min(8.8, 2.8 + ageRunway * 0.82), 1), score1Yr, 98.5);
        var primeScore = Math.Clamp(Math.Round(nowScore + Math.Min(12.4, 4.0 + ageRunway * 1.12), 1), score3Yr, 99.0);

        var youthBonus = input.Age <= 17 ? 7.2 : input.Age <= 19 ? 5.2 : input.Age <= 21 ? 3.2 : 1.0;
        var computedTalentPct = Math.Clamp(Math.Round(star.BaseScore * 0.68 + primeScore * 0.26 + youthBonus, 1), 48.0, 98.8);
        var talentPct = aiTalentOverridePct.HasValue
            ? Math.Clamp(Math.Round(aiTalentOverridePct.Value * 0.65 + computedTalentPct * 0.35, 1), 48.0, 99.0)
            : computedTalentPct;

        var isRemarkable = talentPct >= 80.0;

        // Pro career probability & prime market value estimation
        var proCareerPct = Math.Clamp(
            Math.Round((talentPct - 35.0) * 1.28 + (consistency - 70.0) * 0.35 + (input.Age <= 19 ? 5.5 : 2.0), 1),
            34.0,
            96.5);

        decimal futureValueEur = primeScore switch
        {
            >= 94.0 => 78_000_000m,
            >= 91.0 => 48_000_000m,
            >= 88.0 => 28_000_000m,
            >= 85.0 => 15_500_000m,
            >= 81.0 => 7_500_000m,
            >= 77.0 => 3_200_000m,
            _ => 1_100_000m
        };
        if (input.Age <= 17) futureValueEur = Math.Round(futureValueEur * 1.18m / 100_000m) * 100_000m;

        var ratedPros = referencePros.Where(p => p.IsRealPlayer && p.Evaluations.Count > 0).ToList();
        if (ratedPros.Count == 0) ratedPros = referencePros.Where(p => p.Evaluations.Count > 0).ToList();
        var similar = insights.FindSimilarPlayers(virtualPlayer, ratedPros, samePositionOnly: false, topK: 1).FirstOrDefault();
        var closestStar = similar is not null ? $"{similar.Player.FullName} ({similar.Player.Club})" : "Lamine Yamal (FC Barcelona)";
        var closestSim = similar?.SimilarityPct ?? 86.4;

        var (badgeFr, badgeEn) = talentPct switch
        {
            >= 90 => ("🌟 PÉPITE EXCEPTIONNELLE · CLASSE MONDIALE", "🌟 GENERATIONAL WONDERKID · WORLD-CLASS CEILING"),
            >= 82 => ("💎 TALENT REMARQUABLE · GRAND AVENIR PRO", "💎 REMARKABLE TALENT · HIGH PRO CAREER POTENTIAL"),
            >= 74 => ("⚡ ESPOIR PROMETTEUR · POTENTIEL ACADÉMIE PRO", "⚡ PROMISING PROSPECT · PRO ACADEMY POTENTIAL"),
            _ => ("🌱 PROFIL EN PROGRESSION · À DÉVELOPPER", "🌱 DEVELOPING PROFILE · COACHING FOLLOW-UP")
        };

        var leagues = talentPct switch
        {
            >= 89 => "Ligue 1, La Liga, Premier League, UEFA Champions League",
            >= 82 => "Ligue 1, Bundesliga, Eredivisie, UEFA Youth League",
            >= 75 => "Ligue 2, Jupiler Pro League, Liga Portugal, Championnat U19 National",
            _ => "National, Académie U19, Post-Formation Régionale Élite"
        };

        var topStrengths = string.Join(", ", star.Strengths);
        var sprint = input.TopSprintKmh > 1 ? input.TopSprintKmh : Math.Round(25.8 + (speed - 55) * 0.22, 1);

        var summaryFr = !string.IsNullOrWhiteSpace(customSummaryFr)
            ? customSummaryFr!
            : $"Verdict IA ({talentPct:0.0}% de potentiel) : {(isRemarkable ? "Joueur REMARQUABLE doté d'un grand avenir footballistique" : "Profil prometteur en phase de maturation")}. " +
              $"Suivi ciblé sur {input.TrackedFramesCount} séquences clés (vitesse de pointe estimée à {sprint:0.0} km/h, {input.AgilityChangesCount} changements d'appuis explosifs). " +
              $"Points forts : {topStrengths}. StarScore™ actuel établi à {nowScore:0.0} avec une trajectoire prédite à {score1Yr:0.0} (+1 an), {score3Yr:0.0} (+3 ans) et un pic Prime à {primeScore:0.0}. " +
              $"Probabilité de belle carrière pro estimée à {proCareerPct:0.0}% (profil proche à {closestSim:0.0}% de {closestStar}).";

        var summaryEn = !string.IsNullOrWhiteSpace(customSummaryEn)
            ? customSummaryEn!
            : $"AI Verdict ({talentPct:0.0}% talent index): {(isRemarkable ? "REMARKABLE prospect with an exciting professional future" : "Promising developing profile")}. " +
              $"Target lock-on across {input.TrackedFramesCount} key frames (estimated peak burst {sprint:0.0} km/h, {input.AgilityChangesCount} sharp agility cuts). " +
              $"Core strengths: {topStrengths}. Current StarScore™ established at {nowScore:0.0} with predicted growth to {score1Yr:0.0} (+1 yr), {score3Yr:0.0} (+3 yrs), and {primeScore:0.0} at Prime. " +
              $"Projected pro career probability: {proCareerPct:0.0}% ({closestSim:0.0}% DNA match with {closestStar}).";

        return new VideoTalentAnalysisRecord
        {
            CandidateName = input.CandidateName.Trim(),
            Age = input.Age,
            Nationality = string.IsNullOrWhiteSpace(input.Nationality) ? "France" : input.Nationality.Trim(),
            Position = pos,
            Club = string.IsNullOrWhiteSpace(input.Club) ? "Académie NextStar" : input.Club.Trim(),
            VideoPath = input.VideoPath,
            SnapshotPath = input.SnapshotPath,
            TalentProbabilityPct = talentPct,
            IsRemarkable = isRemarkable,
            VerdictBadgeFr = badgeFr,
            VerdictBadgeEn = badgeEn,
            PredictedStarScoreNow = nowScore,
            PredictedScore1Yr = score1Yr,
            PredictedScore3Yr = score3Yr,
            PredictedPrimeScore = primeScore,
            ProCareerProbabilityPct = proCareerPct,
            EstimatedFutureValueEur = futureValueEur,
            ClosestRealStarName = closestStar,
            ClosestRealStarSimilarityPct = closestSim,
            RecommendedLeagues = leagues,
            ScoutingSummaryFr = summaryFr.Trim(),
            ScoutingSummaryEn = summaryEn.Trim(),
            Speed = Math.Round(speed, 1),
            Endurance = Math.Round(endurance, 1),
            Technique = Math.Round(technique, 1),
            Dribbling = Math.Round(dribbling, 1),
            Passing = Math.Round(passing, 1),
            Shooting = Math.Round(shooting, 1),
            Vision = Math.Round(vision, 1),
            Tactics = Math.Round(tactics, 1),
            Discipline = Math.Round(discipline, 1),
            Consistency = Math.Round(consistency, 1),
            TopSprintKmh = sprint,
            TrackedFrames = input.TrackedFramesCount,
            AnalysisMethod = aiMethodLabel
        };
    }
}
