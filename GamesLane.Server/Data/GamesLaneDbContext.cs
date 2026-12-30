using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GamesLane.Server.Data;

/// <summary>
/// The GamesLane database: saved users, their external accounts, icons, game options, saved games and games played,
/// saved game sessions, the number of games started per day, the anonymous daily activity counts, the iPhones that get
/// turn notifications, the TVs paired with users, the games' settings and search
/// keywords, the reports, blocks and sanctions of users, and the keys that sign login tokens.
/// </summary>
public class GamesLaneDbContext(DbContextOptions<GamesLaneDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>
    /// Registered users and users who sign in with an external account.
    /// </summary>
    public DbSet<User> Users => Set<User>();

    /// <summary>
    /// External accounts linked to users.
    /// </summary>
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();

    /// <summary>
    /// Uploaded user icons.
    /// </summary>
    public DbSet<UserIcon> UserIcons => Set<UserIcon>();

    /// <summary>
    /// Users' preferred options per game.
    /// </summary>
    public DbSet<UserGameOptions> UserGameOptions => Set<UserGameOptions>();

    /// <summary>
    /// Game sessions, saved after every change.
    /// </summary>
    public DbSet<SavedSession> Sessions => Set<SavedSession>();

    /// <summary>
    /// The private games users keep in their Saved games.
    /// </summary>
    public DbSet<SavedGame> SavedGames => Set<SavedGame>();

    /// <summary>
    /// The games started per day and game.
    /// </summary>
    public DbSet<GamePlay> GamePlays => Set<GamePlay>();

    /// <summary>
    /// How often and when each saved user last played each game.
    /// </summary>
    public DbSet<UserGamePlay> UserGamePlays => Set<UserGamePlay>();

    /// <summary>
    /// The anonymous activity counts per day: visits, games opened, created, joined and finished, and invites opened.
    /// </summary>
    public DbSet<ActivityCount> ActivityCounts => Set<ActivityCount>();

    /// <summary>
    /// The phones that get a notification when it is their user's turn.
    /// </summary>
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();

    /// <summary>
    /// The TVs (the TV apps) paired with users.
    /// </summary>
    public DbSet<TvPairing> TvPairings => Set<TvPairing>();

    /// <summary>
    /// The games' settings: their sort priority, and whether only Premium and Admin users can find and start them.
    /// </summary>
    public DbSet<Game> Games => Set<Game>();

    /// <summary>
    /// The words that find each game in the search of the list of games, besides its name.
    /// </summary>
    public DbSet<GameKeyword> GameKeywords => Set<GameKeyword>();

    /// <summary>
    /// Users' reports of other users and their chat messages.
    /// </summary>
    public DbSet<UserReport> UserReports => Set<UserReport>();

    /// <summary>
    /// The users each user blocked.
    /// </summary>
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();

    /// <summary>
    /// The users the admins banned, or whose name or picture they removed.
    /// </summary>
    public DbSet<UserSanction> UserSanctions => Set<UserSanction>();

    /// <summary>
    /// The keys ASP.NET Core uses to encrypt and sign login tokens, so tokens stay valid after a restart.
    /// </summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    /// <summary>
    /// Sets keys, unique indexes, lengths, and deletes a user's external accounts, icons, game options, saved games, games
    /// played and paired TVs with the user. A session that a user saved cannot be deleted while it is saved.
    /// </summary>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Username).HasMaxLength(20);
            user.Property(u => u.NormalizedUsername).HasMaxLength(20);
            user.HasIndex(u => u.NormalizedUsername).IsUnique();
            user.Property(u => u.DisplayName).HasMaxLength(30);
            user.Property(u => u.Icon).HasMaxLength(100);
            user.Property(u => u.LikedGames).HasMaxLength(400);
            user.Property(u => u.UserLevel).HasConversion<string>().HasMaxLength(20).HasDefaultValue(UserLevel.Basic);
            user.Property(u => u.CardStyle).HasMaxLength(20);
            user.Property(u => u.GameCards).HasMaxLength(400);
            user.Property(u => u.CardColors).HasMaxLength(20).HasDefaultValue(UserSettings.FourColors);
            user.Property(u => u.SavedGameLimit).HasDefaultValue(User.DefaultSavedGameLimit);
            user.HasIndex(u => u.LastActiveAt);
            user.HasMany(u => u.ExternalLogins).WithOne().HasForeignKey(l => l.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalLogin>(login =>
        {
            login.HasKey(l => new { l.Provider, l.ProviderKey });
            login.Property(l => l.Provider).HasMaxLength(50);
            login.Property(l => l.ProviderKey).HasMaxLength(200);
            login.Property(l => l.TokenClientId).HasMaxLength(100);
            login.Property(l => l.RefreshToken).HasMaxLength(2000);
        });

        modelBuilder.Entity<UserIcon>(icon =>
        {
            icon.Property(i => i.ContentType).HasMaxLength(50);
            icon.HasOne<User>().WithMany().HasForeignKey(i => i.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserGameOptions>(options =>
        {
            options.HasKey(o => new { o.UserId, o.GameType });
            options.Property(o => o.GameType).HasMaxLength(50);
            options.Property(o => o.Options).HasMaxLength(4000);
            options.HasOne<User>().WithMany().HasForeignKey(o => o.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SavedSession>(session =>
        {
            session.Property(s => s.Id).HasMaxLength(6);
            session.Property(s => s.GameType).HasMaxLength(50);
            session.Property(s => s.Version).HasMaxLength(64);
            session.HasIndex(s => s.UpdatedAt);
        });

        modelBuilder.Entity<SavedGame>(saved =>
        {
            saved.HasKey(g => new { g.UserId, g.SessionId });
            saved.Property(g => g.SessionId).HasMaxLength(6);
            saved.HasIndex(g => g.SessionId);
            saved.HasOne<User>().WithMany().HasForeignKey(g => g.UserId).OnDelete(DeleteBehavior.Cascade);
            saved.HasOne<SavedSession>().WithMany().HasForeignKey(g => g.SessionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GamePlay>(play =>
        {
            play.HasKey(p => new { p.Day, p.GameType });
            play.Property(p => p.GameType).HasMaxLength(50);
        });

        modelBuilder.Entity<UserGamePlay>(play =>
        {
            play.HasKey(p => new { p.UserId, p.GameType });
            play.Property(p => p.GameType).HasMaxLength(50);
            play.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ActivityCount>(count =>
        {
            count.HasKey(c => new { c.Day, c.Event, c.GameType, c.Detail });
            count.Property(c => c.Event).HasMaxLength(30);
            count.Property(c => c.GameType).HasMaxLength(50);
            count.Property(c => c.Detail).HasMaxLength(50);
        });

        modelBuilder.Entity<DeviceToken>(device =>
        {
            device.HasKey(d => d.Token);
            device.Property(d => d.Token).HasMaxLength(DeviceToken.MaxTokenLength);
            device.Property(d => d.Platform).HasConversion<string>().HasMaxLength(10).HasDefaultValue(DevicePlatform.Ios);
            device.Property(d => d.UserKey).HasMaxLength(100);
            device.Property(d => d.Language).HasMaxLength(10);
            device.HasIndex(d => d.UserKey);
            device.HasIndex(d => d.UpdatedAt);
        });

        modelBuilder.Entity<TvPairing>(pairing =>
        {
            pairing.HasKey(p => new { p.UserId, p.TvId });
            pairing.Property(p => p.TvId).HasMaxLength(40);
            pairing.Property(p => p.TvName).HasMaxLength(30);
            pairing.HasIndex(p => p.TvId);
            pairing.HasIndex(p => p.LastActiveAt);
            pairing.HasOne<User>().WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Game>(game =>
        {
            game.HasKey(g => g.GameType);
            game.Property(g => g.GameType).HasMaxLength(50);
        });

        modelBuilder.Entity<GameKeyword>(keyword =>
        {
            keyword.HasKey(k => new { k.GameType, k.Keyword });
            keyword.Property(k => k.GameType).HasMaxLength(50);
            keyword.Property(k => k.Keyword).HasMaxLength(50);
        });

        modelBuilder.Entity<UserReport>(report =>
        {
            report.Property(r => r.Reason).HasConversion<string>().HasMaxLength(20);
            report.Property(r => r.Resolution).HasConversion<string>().HasMaxLength(20);
            report.Property(r => r.Details).HasMaxLength(UserReport.MaxDetailsLength);
            report.Property(r => r.ReporterKey).HasMaxLength(100);
            report.Property(r => r.ReporterName).HasMaxLength(30);
            report.Property(r => r.ReportedKey).HasMaxLength(100);
            report.Property(r => r.ReportedName).HasMaxLength(30);
            report.Property(r => r.ReportedIcon).HasMaxLength(100);
            report.Property(r => r.SessionId).HasMaxLength(6);
            report.Property(r => r.MessageText).HasMaxLength(300);
            report.Property(r => r.RecentMessages).HasMaxLength(2000);
            report.HasIndex(r => r.ResolvedAt);
            report.HasIndex(r => new { r.ReporterKey, r.CreatedAt });
        });

        modelBuilder.Entity<UserBlock>(block =>
        {
            block.Property(b => b.BlockerKey).HasMaxLength(100);
            block.Property(b => b.BlockedKey).HasMaxLength(100);
            block.Property(b => b.BlockedName).HasMaxLength(30);
            block.HasIndex(b => new { b.BlockerKey, b.BlockedKey }).IsUnique();
            block.HasIndex(b => b.BlockedKey);
            block.HasIndex(b => b.GroupId);
        });

        modelBuilder.Entity<UserSanction>(sanction =>
        {
            sanction.HasKey(s => s.UserKey);
            sanction.Property(s => s.UserKey).HasMaxLength(100);
            sanction.Property(s => s.BannedName).HasMaxLength(30);
            sanction.Property(s => s.BannedIcon).HasMaxLength(100);
        });
    }
}
