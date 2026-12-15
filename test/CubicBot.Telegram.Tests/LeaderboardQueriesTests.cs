using CubicBot.Telegram.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CubicBot.Telegram.Tests;

public class LeaderboardQueriesTests
{
    [Test]
    public async Task RanksTopTenPositiveCountersWithUserIdTieBreaker()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "data.db");
        try
        {
            await DatabaseStorage.InitializeAsync(path);
            await using (var seed = BotDatabase.CreateForPath(path))
            {
                for (var i = 1; i <= 15; i++)
                    seed.Users.Add(new UserRecord { GroupId = -1, UserId = i, GrassGrown = i });
                seed.Users.Add(new UserRecord { GroupId = -1, UserId = 20, GrassGrown = 100 });
                seed.Users.Add(new UserRecord { GroupId = -1, UserId = 21, GrassGrown = 100 });
                seed.Users.Add(new UserRecord { GroupId = -1, UserId = 22, GrassGrown = 0 });
                seed.Users.Add(new UserRecord { GroupId = -2, UserId = 30, GrassGrown = long.MaxValue });
                await seed.SaveChangesAsync();
            }

            await using var db = BotDatabase.CreateForPath(path);
            var result = await db.GetLeaderboardAsync(-1, x => x.GrassGrown);
            await Assert.That(result.Count).IsEqualTo(10);
            await Assert.That(result[0]).IsEqualTo(new LeaderboardEntry(20, 100));
            await Assert.That(result[1]).IsEqualTo(new LeaderboardEntry(21, 100));
            await Assert.That(result[2]).IsEqualTo(new LeaderboardEntry(15, 15));
            await Assert.That(result[9]).IsEqualTo(new LeaderboardEntry(8, 8));
            await Assert.That(result.Any(x => x.UserId == 22)).IsFalse();
            await Assert.That(result.Any(x => x.UserId == 30)).IsFalse();

            var empty = await db.GetLeaderboardAsync(-999, x => x.GrassGrown);
            await Assert.That(empty.Count).IsEqualTo(0);

            await Assert.That(async () => await db.GetLeaderboardAsync(-1, x => x.GrassGrown + 1)).Throws<ArgumentException>();
            await Assert.That(async () => await db.GetLeaderboardAsync(-1, x => x.GroupId)).Throws<ArgumentException>();
            await Assert.That(async () => await db.GetLeaderboardAsync(-1, x => x.UserId)).Throws<ArgumentException>();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task LeaderboardQueryUsesPrimaryKeyIndexWithoutSecondaryIndexes()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "data.db");
        try
        {
            await DatabaseStorage.InitializeAsync(path);
            await using var db = BotDatabase.CreateForPath(path);
            await db.Database.OpenConnectionAsync();
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND tbl_name = 'Users' AND sql IS NOT NULL";
            var secondaryIndexCount = Convert.ToInt64(await command.ExecuteScalarAsync());
            await Assert.That(secondaryIndexCount).IsEqualTo(0L);

            command.CommandText = """
                EXPLAIN QUERY PLAN
                SELECT UserId, GrassGrown
                FROM Users
                WHERE GroupId = -1 AND GrassGrown > 0
                ORDER BY GrassGrown DESC, UserId ASC
                LIMIT 10
                """;
            List<string> details = [];
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                details.Add(reader.GetString(3));

            var plan = string.Join(" | ", details);
            await Assert.That(plan).Contains("SEARCH Users USING INDEX");
            await Assert.That(plan).Contains("GroupId=?");
            await Assert.That(plan).DoesNotContain("SCAN Users");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }
}
