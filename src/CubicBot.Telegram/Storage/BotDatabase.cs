using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CubicBot.Telegram.Storage;

public sealed class BotDatabase(DbContextOptions<BotDatabase> options) : DbContext(options)
{
    public const string ConnectionStringName = "BotDatabase";
    public const string DefaultPath = "data.db";
    public const string DefaultConnectionString = "Data Source=data.db";

    private static readonly string[] s_leaderboardColumns =
    [
        nameof(UserRecord.ApologiesSent),
        nameof(UserRecord.ApologiesReceived),
        nameof(UserRecord.ChantsUsed),
        nameof(UserRecord.DrinksTaken),
        nameof(UserRecord.MesUsed),
        nameof(UserRecord.ThankYousSent),
        nameof(UserRecord.ThankYousReceived),
        nameof(UserRecord.DicesThrown),
        nameof(UserRecord.DartsThrown),
        nameof(UserRecord.BasketballsThrown),
        nameof(UserRecord.SoccerGoals),
        nameof(UserRecord.SlotMachineRolled),
        nameof(UserRecord.PinsKnocked),
        nameof(UserRecord.SexInitiated),
        nameof(UserRecord.ArrestsReceived),
        nameof(UserRecord.InterrogationsInitiated),
        nameof(UserRecord.InterrogatedByOthers),
        nameof(UserRecord.SystemctlCommandsUsed),
        nameof(UserRecord.GrassGrown),
        nameof(UserRecord.CommandsHandled),
        nameof(UserRecord.MessagesProcessed),
        nameof(UserRecord.TwoTripleThreesUsed),
        nameof(UserRecord.ParenthesesUnenclosed),
    ];

    public DbSet<UserRecord> Users => Set<UserRecord>();
    public DbSet<GroupRecord> Groups => Set<GroupRecord>();
    public DbSet<PronounEntry> Pronouns => Set<PronounEntry>();

    public static DbContextOptions<BotDatabase> CreateOptions(string connectionString = DefaultConnectionString) =>
        new DbContextOptionsBuilder<BotDatabase>()
            .UseSqlite(connectionString)
            .Options;

    public static BotDatabase CreateForPath(string path, bool pooling = true)
    {
        var builder = new SqliteConnectionStringBuilder { DataSource = path };
        if (!pooling)
            builder.Pooling = false;
        return new BotDatabase(CreateOptions(builder.ToString()));
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Ignore<ChatCounters>();

        modelBuilder.Entity<GroupRecord>(entity =>
        {
            entity.ToTable("Groups");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).ValueGeneratedNever();
        });

        modelBuilder.Entity<UserRecord>(entity =>
        {
            entity.ToTable("Users");
            entity.HasKey(x => new { x.GroupId, x.UserId });
            entity.Ignore(x => x.ListedPronouns);
            entity.HasMany(x => x.Pronouns)
                .WithOne()
                .HasForeignKey(x => new { x.GroupId, x.UserId })
                .OnDelete(DeleteBehavior.Cascade);

            foreach (var column in s_leaderboardColumns)
            {
                entity.HasIndex(nameof(UserRecord.GroupId), column, nameof(UserRecord.UserId))
                    .IsDescending(false, true, false)
                    .HasFilter($"\"{column}\" > 0");
            }
        });

        modelBuilder.Entity<PronounEntry>(entity =>
        {
            entity.ToTable("Pronouns");
            entity.HasKey(x => new { x.GroupId, x.UserId, x.Kind, x.Position });
        });
    }
}
