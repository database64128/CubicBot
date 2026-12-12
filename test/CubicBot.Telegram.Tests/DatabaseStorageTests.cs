using CubicBot.Telegram.Stats;
using CubicBot.Telegram.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Text.Json;
using System.Threading.Channels;
using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram.Tests;

public class DatabaseStorageTests
{
    [Test]
    public async Task MigratesLegacyDataAndPersistsSubsequentChanges()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var json = Path.Combine(directory, "data.json");
        var database = Path.Combine(directory, "data.db");
        try
        {
            var custom = new Pronouns("subject", "object", "determiner", "possessive", "reflexive");
            var personal = new Legacy.UserData { MessagesProcessed = long.MaxValue, DefaultPronouns = custom, PreferredPronouns = Pronouns.Neutral, PronounList = [custom, Pronouns.Neutral] };
            var member = new Legacy.UserData { GrassGrown = 7, InterrogatedByOthers = 3, ParenthesesUnenclosed = 4, PreferredPronouns = custom, PronounList = [Pronouns.Feminine, custom] };
            var legacy = new Legacy.Data { Version = 1, Users = { [42] = personal }, Groups = { [-100] = new Legacy.GroupData { Members = { [42] = member } } } };
            var source = JsonSerializer.Serialize(legacy, Legacy.DataJsonSerializerContext.Default.Data);
            await File.WriteAllTextAsync(json, source);

            await Legacy.JsonMigration.MigrateAsync(json, database);
            await Assert.That(await File.ReadAllTextAsync(json)).IsEqualTo(source);
            await using (var db = BotDatabase.CreateForPath(database))
            {
                var group = await db.Groups.SingleAsync();
                var user = await db.Users.SingleAsync(x => x.GroupId == 0);
                await Assert.That(group.GrassGrown).IsEqualTo(7L);
                await Assert.That(group.InterrogatedByOthers).IsEqualTo(3L);
                await Assert.That(group.ParenthesesUnenclosed).IsEqualTo(4L);
                await Assert.That(user.MessagesProcessed).IsEqualTo(long.MaxValue);
                await Assert.That(await db.Pronouns.CountAsync()).IsEqualTo(7);
            }

            var message = new Message { Chat = new Chat { Id = -100, Type = ChatType.Supergroup }, From = new User { Id = 42, FirstName = "User" } };
            var client = new TelegramBotClient("123:token");
            await using (var db = BotDatabase.CreateForPath(database))
            {
                var context = await MessageContext.CreateAsync(client, message, db);
                var user = context.Personal;
                await Assert.That(user.GetPronouns(PronounKind.Default)).IsEqualTo(custom);
                await Assert.That(user.ListedPronouns.Count()).IsEqualTo(2);
                await Assert.That(context.Member!.GetPronouns(PronounKind.Preferred)).IsEqualTo(custom);
                user.RemovePronouns(custom);
                user.SetPronouns(PronounKind.Default, null);
                context.Member.GrassGrown++;
                await db.SaveChangesAsync();
            }
            await using (var db = BotDatabase.CreateForPath(database))
            {
                var context = await MessageContext.CreateAsync(client, message, db);
                await Assert.That(context.Personal.GetPronouns(PronounKind.Default)).IsNull();
                await Assert.That(context.Personal.ListedPronouns.Count()).IsEqualTo(1);
                await Assert.That(context.Personal.ListedPronouns.Single().Value).IsEqualTo(Pronouns.Neutral);
                await Assert.That(context.Member!.GrassGrown).IsEqualTo(8L);
                var memberPronouns = context.Member.ListedPronouns.Select(x => x.Value).ToArray();
                await Assert.That(memberPronouns.Length).IsEqualTo(2);
                await Assert.That(memberPronouns[0]).IsEqualTo(Pronouns.Feminine);
                await Assert.That(memberPronouns[1]).IsEqualTo(custom);
            }
            await Assert.That(async () => await Legacy.JsonMigration.MigrateAsync(json, database)).Throws<IOException>();
            await using var verify = BotDatabase.CreateForPath(database);
            await Assert.That((await verify.Users.SingleAsync(x => x.GroupId == -100)).GrassGrown).IsEqualTo(8L);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    [Arguments(0)]
    [Arguments(2)]
    public async Task AllCountersRoundTripForSupportedVersions(int version)
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var json = Path.Combine(directory, "data.json");
        var database = Path.Combine(directory, "data.db");
        try
        {
            var user = new Legacy.UserData { EnsureParenthesisEnclosure = true };
            var group = new Legacy.GroupData { EnsureParenthesisEnclosure = true };
            ulong value = 1;
            foreach (var property in typeof(Legacy.UserData).GetProperties().Where(x => x.PropertyType == typeof(ulong)))
                property.SetValue(user, value++);
            foreach (var property in typeof(Legacy.GroupData).GetProperties().Where(x => x.PropertyType == typeof(ulong)))
                property.SetValue(group, value++);
            var legacy = new Legacy.Data { Version = version, Users = { [1] = user }, Groups = { [-1] = group } };
            await File.WriteAllTextAsync(json, JsonSerializer.Serialize(legacy, Legacy.DataJsonSerializerContext.Default.Data));
            await Legacy.JsonMigration.MigrateAsync(json, database);
            await DatabaseStorage.InitializeAsync(database);
            await using var db = BotDatabase.CreateForPath(database);
            var actualUser = await db.Users.SingleAsync();
            var actualGroup = await db.Groups.SingleAsync();
            foreach (var property in typeof(Legacy.UserData).GetProperties().Where(x => x.PropertyType == typeof(ulong)))
                await Assert.That(typeof(UserRecord).GetProperty(property.Name)!.GetValue(actualUser)).IsEqualTo(checked((long)(ulong)property.GetValue(user)!));
            foreach (var property in typeof(Legacy.GroupData).GetProperties().Where(x => x.PropertyType == typeof(ulong)))
                await Assert.That(typeof(GroupRecord).GetProperty(property.Name)!.GetValue(actualGroup)).IsEqualTo(checked((long)(ulong)property.GetValue(group)!));
            await Assert.That(actualUser.EnsureParenthesisEnclosure).IsTrue();
            await Assert.That(actualGroup.EnsureParenthesisEnclosure).IsTrue();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task LeaderboardLoadsOtherMembersWithoutChangingTheirPronouns()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            await DatabaseStorage.InitializeAsync(database);
            await using (var seed = BotDatabase.CreateForPath(database))
            {
                seed.Groups.Add(new GroupRecord { Id = -1 });
                seed.Users.Add(new UserRecord { GroupId = -1, UserId = 2, GrassGrown = 9 });
                seed.Users.Add(new UserRecord { GroupId = 0, UserId = 2 });
                seed.Pronouns.Add(PronounEntry.Create(-1, 2, PronounKind.Preferred, 0, Pronouns.Feminine));
                seed.Pronouns.Add(PronounEntry.Create(0, 2, PronounKind.Default, 0, Pronouns.Feminine));
                await seed.SaveChangesAsync();
            }
            var client = new TelegramBotClient("123:token");
            var chat = new Chat { Id = -1, Type = ChatType.Supergroup };
            var message = new Message { Chat = chat, From = new User { Id = 1, FirstName = "One" } };
            await using (var db = BotDatabase.CreateForPath(database))
            {
                await MessageContext.CreateAsync(client, message, db);
                var leaderboard = await db.GetLeaderboardAsync(-1, x => x.GrassGrown);
                await Assert.That(leaderboard.Single(x => x.UserId == 2).Value).IsEqualTo(9L);
                await db.SaveChangesAsync();
            }
            message.ReplyToMessage = new Message { Chat = chat, From = new User { Id = 2, FirstName = "Two" } };
            await using (var db = BotDatabase.CreateForPath(database))
            {
                var context = await MessageContext.CreateAsync(client, message, db);
                await Assert.That(context.ReplyToMessageContext!.Personal.GetPronouns(PronounKind.Default)).IsEqualTo(Pronouns.Feminine);
                await Assert.That(context.ReplyToMessageContext.Member!.GetPronouns(PronounKind.Preferred)).IsEqualTo(Pronouns.Feminine);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task UpdateHandlerPersistsGroupAndPrivateMessagesConcurrentlyWithoutLosingUpdates()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            var dbFactory = new PooledDbContextFactory<BotDatabase>(BotDatabase.CreateOptions(new SqliteConnectionStringBuilder { DataSource = database }.ToString()));
            await DatabaseStorage.InitializeAsync(dbFactory);
            var options = new BotOptions { EnableCommands = false, Stats = new StatsOptions { EnableGrass = false, EnableTwoTripleThree = false, EnableParenthesisEnclosure = false } };
            var handler = new UpdateHandler("bot", options, dbFactory, NullLogger.Instance, new TelegramBotClient("123:token"));
            var channel = Channel.CreateUnbounded<Update>();
            var sender = new User { Id = 42, FirstName = "User" };
            const int groupMessageCount = 25;
            for (var i = 1; i <= groupMessageCount; i++)
                await channel.Writer.WriteAsync(new Update { Id = i, Message = new Message { Chat = new Chat { Id = -1, Type = ChatType.Supergroup }, From = sender } });
            await channel.Writer.WriteAsync(new Update { Id = 100, Message = new Message { Chat = new Chat { Id = 42, Type = ChatType.Private }, From = sender } });
            channel.Writer.Complete();
            await handler.RunAsync(channel.Reader);

            await using var db = await dbFactory.CreateDbContextAsync();
            await Assert.That((await db.Groups.SingleAsync()).MessagesProcessed).IsEqualTo(groupMessageCount);
            await Assert.That((await db.Users.SingleAsync(x => x.GroupId == -1)).MessagesProcessed).IsEqualTo(groupMessageCount);
            await Assert.That((await db.Users.SingleAsync(x => x.GroupId == 0)).MessagesProcessed).IsEqualTo(1L);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task UpdateHandlerProcessesSlowCommandsInParallelWithOtherMessages()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            var dbFactory = new PooledDbContextFactory<BotDatabase>(BotDatabase.CreateOptions(new SqliteConnectionStringBuilder { DataSource = database }.ToString()));
            await DatabaseStorage.InitializeAsync(dbFactory);

            var releaseSlowSend = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var slowSendStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var fastSendCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var botClient = new StubTelegramBotClient(async (request, ct) =>
            {
                if (request is global::Telegram.Bot.Requests.SendMessageRequest { Text: var text } && text.Contains("🥺", StringComparison.Ordinal))
                {
                    slowSendStarted.TrySetResult();
                    await releaseSlowSend.Task.WaitAsync(ct);
                }
                else
                {
                    fastSendCompleted.TrySetResult();
                }
                return new Message { Id = 1 };
            });

            var options = new BotOptions();
            var handler = new UpdateHandler("bot", options, dbFactory, NullLogger.Instance, botClient);
            var channel = Channel.CreateUnbounded<Update>();
            var sender = new User { Id = 42, FirstName = "User" };
            var chat = new Chat { Id = -1, Type = ChatType.Supergroup };

            await channel.Writer.WriteAsync(new Update { Id = 1, Message = new Message { Id = 1, Chat = chat, From = sender, Text = "/apologize" } });
            var runTask = handler.RunAsync(channel.Reader);

            await slowSendStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            await channel.Writer.WriteAsync(new Update { Id = 2, Message = new Message { Id = 2, Chat = chat, From = sender, Text = "/thanks" } });
            await fastSendCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));

            releaseSlowSend.SetResult();
            channel.Writer.Complete();
            await runTask;

            await using var db = await dbFactory.CreateDbContextAsync();
            var member = await db.Users.SingleAsync(x => x.GroupId == -1 && x.UserId == 42);
            await Assert.That(member.CommandsHandled).IsEqualTo(2L);
            await Assert.That(member.ApologiesReceived).IsEqualTo(1L);
            await Assert.That(member.ThanksSaid).IsEqualTo(1L);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task AddCubicBotBindsConfigurationAndDatabaseConnectionString()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "custom.db");
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:BotDatabase"] = new SqliteConnectionStringBuilder { DataSource = database }.ToString(),
                    ["Bot:BotToken"] = "123:token",
                    ["Bot:EnableStats"] = "false",
                })
                .Build();

            var services = new ServiceCollection();
            services.AddCubicBot(configuration);
            await using var provider = services.BuildServiceProvider();

            var options = provider.GetRequiredService<IOptions<BotOptions>>().Value;
            await Assert.That(options.BotToken).IsEqualTo("123:token");
            await Assert.That(options.EnableStats).IsFalse();

            var factory = provider.GetRequiredService<IDbContextFactory<BotDatabase>>();
            await DatabaseStorage.InitializeAsync(factory);
            await Assert.That(File.Exists(database)).IsTrue();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task RejectsUnrecognizedDatabase()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = database, Pooling = false }.ToString()))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE unrelated (id INTEGER)";
                await command.ExecuteNonQueryAsync();
            }
            await Assert.That(async () => await DatabaseStorage.InitializeAsync(database)).Throws<InvalidDataException>();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task InvalidInputDoesNotCreateDestination()
    {
        var directory = Path.Combine(Environment.CurrentDirectory, "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var json = Path.Combine(directory, "data.json");
        var database = Path.Combine(directory, "data.db");
        try
        {
            await File.WriteAllTextAsync(json, "{\"Version\":999}");
            await Assert.That(async () => await Legacy.JsonMigration.MigrateAsync(json, database)).Throws<NotSupportedException>();
            await Assert.That(File.Exists(database)).IsFalse();
            await File.WriteAllTextAsync(json, "null");
            await Assert.That(async () => await Legacy.JsonMigration.MigrateAsync(json, database)).Throws<InvalidDataException>();
            await Assert.That(File.Exists(database)).IsFalse();
            await File.WriteAllTextAsync(json, "{\"Groups\":{\"0\":{}}}");
            await Assert.That(async () => await Legacy.JsonMigration.MigrateAsync(json, database)).Throws<InvalidDataException>();
            await Assert.That(File.Exists(database)).IsFalse();
            await File.WriteAllTextAsync(json, "{\"Users\":{\"1\":{\"PronounList\":[{\"Subject\":null,\"Object\":\"x\",\"PossessiveDeterminer\":\"x\",\"PossessivePronoun\":\"x\",\"Reflexive\":\"x\"}]}}}");
            await Assert.That(async () => await Legacy.JsonMigration.MigrateAsync(json, database)).Throws<DbUpdateException>();
            await Assert.That(File.Exists(database)).IsFalse();
            await Assert.That(Directory.GetFiles(directory).Length).IsEqualTo(1);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    private sealed class StubTelegramBotClient(Func<IRequest, CancellationToken, Task<object?>> handler) : ITelegramBotClient
    {
        public bool LocalBotServer => false;
        public long BotId => 123;
        public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(100);
        public IExceptionParser ExceptionsParser { get; set; } = new DefaultExceptionParser();
        public event AsyncEventHandler<ApiRequestEventArgs>? OnMakingApiRequest;
        public event AsyncEventHandler<ApiResponseEventArgs>? OnApiResponseReceived;

        public async Task<TResponse> SendRequest<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            _ = OnMakingApiRequest;
            _ = OnApiResponseReceived;
            var result = await handler(request, cancellationToken);
            return (TResponse)result!;
        }

        public Task<TResponse> MakeRequest<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
            => SendRequest(request, cancellationToken);

        public Task<bool> TestApi(CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task DownloadFile(string filePath, Stream destination, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DownloadFile(TGFile file, Stream destination, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
