using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CubicBot.Telegram.Storage;

public sealed class BotDatabase(DbContextOptions<BotDatabase> options) : DbContext(options)
{
    public const string ConnectionStringName = "BotDatabase";
    public const string DefaultPath = "data.db";
    public const string DefaultConnectionString = "Data Source=data.db";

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
        });

        modelBuilder.Entity<PronounEntry>(entity =>
        {
            entity.ToTable("Pronouns");
            entity.HasKey(x => new { x.GroupId, x.UserId, x.Kind, x.Position });
        });
    }
}
