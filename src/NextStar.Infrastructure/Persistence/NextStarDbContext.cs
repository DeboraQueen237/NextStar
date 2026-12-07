using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NextStar.Domain;

namespace NextStar.Infrastructure.Persistence;

public sealed class NextStarDbContext(DbContextOptions<NextStarDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();
    public DbSet<Evaluation> Evaluations => Set<Evaluation>();
    public DbSet<Performance> Performances => Set<Performance>();
    public DbSet<CareerEntry> Careers => Set<CareerEntry>();
    public DbSet<InjuryRecord> Injuries => Set<InjuryRecord>();
    public DbSet<AwardRecord> Awards => Set<AwardRecord>();
    public DbSet<ScoutObservation> ScoutObservations => Set<ScoutObservation>();
    public DbSet<AlertItem> Alerts => Set<AlertItem>();
    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<PositionWeightProfile> WeightProfiles => Set<PositionWeightProfile>();
    public DbSet<SavedLineup> SavedLineups => Set<SavedLineup>();
    public DbSet<CoachSessionRecord> CoachSessions => Set<CoachSessionRecord>();
    public DbSet<AppUser> Users => Set<AppUser>();

    // Social Network & Video AI Hub tables
    public DbSet<SocialPost> SocialPosts => Set<SocialPost>();
    public DbSet<SocialComment> SocialComments => Set<SocialComment>();
    public DbSet<TeamChatMessage> TeamChatMessages => Set<TeamChatMessage>();
    public DbSet<FollowSuggestion> FollowSuggestions => Set<FollowSuggestion>();
    public DbSet<FootballVideoClip> VideoClips => Set<FootballVideoClip>();
    public DbSet<VideoTalentAnalysisRecord> VideoAnalyses => Set<VideoTalentAnalysisRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        modelBuilder.Entity<Player>(b =>
        {
            b.HasKey(x => x.Id);
            b.Property(x => x.FirstName).HasMaxLength(80).IsRequired();
            b.Property(x => x.LastName).HasMaxLength(80).IsRequired();
            b.Property(x => x.Nationality).HasMaxLength(80);
            b.Property(x => x.Club).HasMaxLength(120);
            b.Property(x => x.Avatar)
                .HasConversion(
                    v => JsonSerializer.Serialize(v, jsonOptions),
                    v => JsonSerializer.Deserialize<AvatarProfile>(v, jsonOptions) ?? new AvatarProfile());
            b.HasMany(x => x.Evaluations).WithOne().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Performances).WithOne().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Careers).WithOne().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Injuries).WithOne().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.Awards).WithOne().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
            b.HasMany(x => x.ScoutObservations).WithOne().HasForeignKey(x => x.PlayerId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Evaluation>(b =>
        {
            b.HasKey(x => x.Id);
            b.Ignore(x => x.Criteria);
        });

        modelBuilder.Entity<Performance>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<CareerEntry>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<InjuryRecord>(b =>
        {
            b.HasKey(x => x.Id);
            b.Ignore(x => x.DurationDays);
        });
        modelBuilder.Entity<AwardRecord>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<ScoutObservation>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<AlertItem>(b =>
        {
            b.HasKey(x => x.Id);
            b.Ignore(x => x.IsRead);
        });
        modelBuilder.Entity<AuditLogEntry>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<PositionWeightProfile>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<SavedLineup>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<CoachSessionRecord>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<AppUser>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<SocialPost>(b =>
        {
            b.HasKey(x => x.Id);
            b.HasMany(x => x.Comments).WithOne().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<SocialComment>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<TeamChatMessage>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<FollowSuggestion>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<FootballVideoClip>(b => b.HasKey(x => x.Id));
        modelBuilder.Entity<VideoTalentAnalysisRecord>(b => b.HasKey(x => x.Id));
    }

    public async Task<string> CreateBackupAsync(string backupDirectory, CancellationToken ct = default)
    {
        Directory.CreateDirectory(backupDirectory);
        var fileName = $"nextstar-backup-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db";
        var fullPath = Path.Combine(backupDirectory, fileName);
        await Database.ExecuteSqlAsync($"VACUUM INTO {fullPath}", ct);
        return fullPath;
    }
}
