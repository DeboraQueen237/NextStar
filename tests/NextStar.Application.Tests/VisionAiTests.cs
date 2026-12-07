using System.Diagnostics;
using NextStar.Application.Scoring;
using NextStar.Application.Vision;
using NextStar.Domain;
using Shouldly;

namespace NextStar.Application.Tests;

public sealed class VisionAiTests
{
    private static List<Player> BuildReferencePros()
    {
        var yamal = new Player
        {
            FirstName = "Lamine",
            LastName = "Yamal",
            BirthDate = new DateOnly(2007, 7, 13),
            Nationality = "Espagne",
            Club = "FC Barcelona",
            PrimaryPosition = PlayerPosition.Winger,
            IsRealPlayer = true
        };
        yamal.Evaluations.Add(new Evaluation
        {
            PlayerId = yamal.Id,
            Speed = 93, Endurance = 84, Technique = 96, Dribbling = 97,
            Passing = 91, Shooting = 86, Vision = 95, Tactics = 85,
            Discipline = 86, Consistency = 92
        });

        var baleba = new Player
        {
            FirstName = "Carlos",
            LastName = "Baleba",
            BirthDate = new DateOnly(2004, 1, 3),
            Nationality = "Cameroun",
            Club = "Manchester United",
            PrimaryPosition = PlayerPosition.DefensiveMidfielder,
            IsRealPlayer = true
        };
        baleba.Evaluations.Add(new Evaluation
        {
            PlayerId = baleba.Id,
            Speed = 86, Endurance = 93, Technique = 85, Dribbling = 86,
            Passing = 84, Shooting = 76, Vision = 83, Tactics = 86,
            Discipline = 84, Consistency = 86
        });

        return [yamal, baleba];
    }

    [Fact]
    public void VideoTalentAnalyzer_detects_remarkable_wonderkid_and_predicts_career_trajectory()
    {
        var calc = new StarScoreCalculator();
        var insights = new PlayerInsightsService(calc);
        var analyzer = new VideoTalentAnalyzerService(calc, insights);

        var telemetry = new VideoTelemetryInput(
            CandidateName: "Yanis Kouamé",
            Age: 16,
            Nationality: "France",
            Position: PlayerPosition.Winger,
            Club: "US Torcy U16",
            VideoPath: "u16_torcy_talent_action.mp4",
            SnapshotPath: null,
            AvgMotionIntensity: 86.0,
            PeakBurstIntensity: 93.0,
            AgilityChangesCount: 10,
            SpatialCoveragePct: 82.0,
            TempoConsistencyPct: 87.0,
            TopSprintKmh: 33.8,
            TrackedFramesCount: 24,
            VideoDurationSeconds: 14.0);

        var report = analyzer.AnalyzeVideoTalent(telemetry, BuildReferencePros());

        report.TalentProbabilityPct.ShouldBeInRange(80.0, 99.0);
        report.IsRemarkable.ShouldBeTrue();
        report.PredictedScore1Yr.ShouldBeGreaterThanOrEqualTo(report.PredictedStarScoreNow);
        report.PredictedScore3Yr.ShouldBeGreaterThanOrEqualTo(report.PredictedScore1Yr);
        report.PredictedPrimeScore.ShouldBeGreaterThanOrEqualTo(report.PredictedScore3Yr);
        report.ProCareerProbabilityPct.ShouldBeGreaterThan(70.0);
        report.EstimatedFutureValueEur.ShouldBeGreaterThan(5_000_000m);
        report.Dribbling.ShouldBeGreaterThan(80.0);
        report.Speed.ShouldBeGreaterThan(80.0);
        report.ClosestRealStarName.ShouldContain("FC Barcelona");
        report.ScoutingSummaryFr.ShouldNotBeNullOrWhiteSpace();
        report.ScoutingSummaryEn.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task AiScoutingProvider_falls_back_cleanly_to_eco_neural_ai_without_api_key()
    {
        var calc = new StarScoreCalculator();
        var insights = new PlayerInsightsService(calc);
        var analyzer = new VideoTalentAnalyzerService(calc, insights);
        var provider = new AiScoutingProviderService(analyzer);

        var telemetry = new VideoTelemetryInput(
            "Ibrahim Traoré", 18, "Cameroun", PlayerPosition.CentralMidfielder, "EFBC Douala",
            "clip.mp4", null, 79.0, 86.0, 7, 80.0, 84.0, 31.9, 22, 18.0);

        var cfg = new AiScoutingConfig
        {
            PreferredEngine = AiEngineMode.EcoNeuralLocal,
            GeminiApiKey = string.Empty,
            OpenAiApiKey = string.Empty
        };

        var result = await provider.AnalyzeWithAiAsync(telemetry, [new byte[] { 1, 2, 3 }], BuildReferencePros(), cfg);

        result.ShouldNotBeNull();
        result.TalentProbabilityPct.ShouldBeGreaterThan(65.0);
        result.ProCareerProbabilityPct.ShouldBeGreaterThan(40.0);
        result.AnalysisMethod.ShouldContain("Eco-Neural");
    }

    [Fact]
    public void Eco_cpu_video_frame_tracker_caps_frames_and_extracts_keyframes_quickly()
    {
        var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        var sampleVideo = Path.Combine(repoRoot, "src", "NextStar.Desktop", "Assets", "Videos", "u16_torcy_talent_action.mp4");
        if (!File.Exists(sampleVideo)) return;

        var service = new VideoFrameAnalysisService();
        var sw = Stopwatch.StartNew();
        var res = service.Analyze(sampleVideo);
        sw.Stop();

        res.SampledFrames.ShouldBeLessThanOrEqualTo(28);
        res.ThumbnailJpeg.Length.ShouldBeGreaterThan(500);
        res.KeyframesJpeg.Count.ShouldBeInRange(1, 3);
        res.TargetTrackPoints.Count.ShouldBeGreaterThan(5);
        res.EstimatedTopSprintKmh.ShouldBeInRange(26.0, 36.0);
        sw.ElapsedMilliseconds.ShouldBeLessThan(3500);
    }
}
