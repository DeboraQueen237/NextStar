using System.Text;
using NextStar.Domain;
using NextStar.Infrastructure.Services;
using Shouldly;

namespace NextStar.Application.Tests;

public sealed class DesktopRepositoryIntegrationTests
{
    [Fact]
    public async Task Repository_seeds_18_real_players_videos_social_posts_and_exports_reports()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), $"nextstar-test-{Guid.NewGuid():N}");
        try
        {
            var repo = new NextStarDesktopRepository(tempRoot);

            File.Exists(repo.DatabasePath).ShouldBeTrue();
            var players = repo.SearchPlayers();
            players.Count.ShouldBe(18);
            players.All(p => p.IsRealPlayer && p.Evaluations >= 4 && p.Score > 75).ShouldBeTrue();

            var yamal = players.First(p => p.Name.Contains("Yamal"));
            var detail = repo.GetPlayerDetail(yamal.Id);
            detail.ShouldNotBeNull();
            detail!.Projections.Count.ShouldBe(3);
            detail.SimilarPlayers.ShouldNotBeEmpty();
            detail.TrainingPlan.ShouldNotBeEmpty();

            repo.GetVideoClips().Count.ShouldBe(5);
            repo.GetSocialPosts().Count.ShouldBeGreaterThanOrEqualTo(6);
            repo.GetFollowSuggestions().Count.ShouldBe(4);
            repo.GetRoomMessages("Vestiaire Pro").Count.ShouldBeGreaterThanOrEqualTo(2);

            var analyses = repo.GetVideoAnalyses();
            analyses.ShouldNotBeEmpty();

            var promoted = repo.PromoteVideoCandidateToSquad(analyses[0], "Test Scout");
            promoted.ShouldNotBeNull();
            promoted.Evaluations.ShouldBe(1);
            promoted.Score.ShouldBeGreaterThan(75);

            var playerPdf = repo.PdfGenerator.GeneratePlayerReport(detail, "fr");
            Encoding.ASCII.GetString(playerPdf, 0, 4).ShouldBe("%PDF");

            var visionPdf = repo.PdfGenerator.GenerateVideoTalentReport(analyses[0], "fr");
            Encoding.ASCII.GetString(visionPdf, 0, 4).ShouldBe("%PDF");

            var excel = repo.ExcelCsv.ExportPlayersExcel(players);
            excel.Length.ShouldBeGreaterThan(1000);

            var backupPath = await repo.BackupDatabaseAsync();
            File.Exists(backupPath).ShouldBeTrue();
        }
        finally
        {
            try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true); } catch { }
        }
    }
}
