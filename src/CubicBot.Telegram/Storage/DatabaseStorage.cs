using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace CubicBot.Telegram.Storage;

public static class DatabaseStorage
{
    public static async Task InitializeAsync(IDbContextFactory<BotDatabase> dbFactory, CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        EnsureNoUnmigratedLegacyData(db.Database.GetConnectionString());
        await InitializeSchemaAsync(db, enableWal: true, cancellationToken);
    }

    public static async Task InitializeAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var db = BotDatabase.CreateForPath(path);
        EnsureNoUnmigratedLegacyData(db.Database.GetConnectionString());
        await InitializeSchemaAsync(db, enableWal: true, cancellationToken);
    }

    public static async Task InitializeSchemaAsync(BotDatabase db, bool enableWal = true, CancellationToken cancellationToken = default)
    {
        var created = await db.Database.EnsureCreatedAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
            await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            if (created)
            {
                command.CommandText = "PRAGMA user_version = 1";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            command.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
            if (version != 1)
                throw new InvalidDataException($"Unsupported SQLite database schema version {version}.");

            if (enableWal)
            {
                command.CommandText = "PRAGMA journal_mode = WAL";
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        finally
        {
            if (shouldClose)
                await db.Database.CloseConnectionAsync();
        }
    }

    private static void EnsureNoUnmigratedLegacyData(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource) ||
            builder.DataSource == ":memory:" ||
            builder.Mode == SqliteOpenMode.Memory)
        {
            return;
        }

        if (File.Exists(builder.DataSource))
            return;

        var dbDirectory = Path.GetDirectoryName(Path.GetFullPath(builder.DataSource));
        var legacyBesideDb = dbDirectory is null ? null : Path.Combine(dbDirectory, "data.json");
        if (File.Exists("data.json") || (legacyBesideDb is not null && File.Exists(legacyBesideDb)))
            throw new InvalidOperationException("Legacy data.json found. Stop the bot and run the tool's data migrate command before starting it.");
    }
}
