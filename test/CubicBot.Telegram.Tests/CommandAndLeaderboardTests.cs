using CubicBot.Telegram.Commands;
using CubicBot.Telegram.Stats;
using CubicBot.Telegram.Storage;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using System.Collections.Concurrent;
using System.Threading.Channels;
using Telegram.Bot;
using Telegram.Bot.Args;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Requests;
using Telegram.Bot.Requests.Abstractions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram.Tests;

public class CommandAndLeaderboardTests
{
    [Test]
    public async Task LeaderboardCommandsReadCommittedUpdatesWithConsistentTotals()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            var dbFactory = new PooledDbContextFactory<BotDatabase>(BotDatabase.CreateOptions(new SqliteConnectionStringBuilder { DataSource = database }.ToString()));
            await DatabaseStorage.InitializeAsync(dbFactory);

            ConcurrentQueue<EditMessageTextRequest> edits = new();
            var botClient = new StubBotClient((request, _) =>
            {
                return request switch
                {
                    SendMessageRequest => Task.FromResult<object?>(new Message { Id = 10 }),
                    GetChatMemberRequest => Task.FromResult<object?>(new ChatMemberMember { User = new User { Id = 42, FirstName = "Alice" } }),
                    EditMessageTextRequest edit => RecordEdit(edits, edit),
                    _ => Task.FromResult<object?>(null),
                };
            });

            var handler = new UpdateHandler("bot", new BotOptions(), dbFactory, NullLogger.Instance, botClient);
            var channel = Channel.CreateUnbounded<Update>();
            var chat = new Chat { Id = -100, Type = ChatType.Supergroup };
            var sender = new User { Id = 42, FirstName = "Alice" };

            await channel.Writer.WriteAsync(new Update { Id = 1, Message = new Message { Id = 1, Chat = chat, From = sender, Text = "/leaderboard_demanding" } });
            await channel.Writer.WriteAsync(new Update { Id = 2, Message = new Message { Id = 2, Chat = chat, From = sender, Text = "/leaderboard_talkative" } });
            channel.Writer.Complete();

            await handler.RunAsync(channel.Reader);

            var editTexts = edits.Select(x => x.Text ?? "").ToArray();
            await Assert.That(editTexts.Length).IsEqualTo(2);
            await Assert.That(editTexts.Any(t => t.Contains("No stats.", StringComparison.Ordinal))).IsFalse();

            var demandingEdit = editTexts.Single(t => t.Contains("demanding", StringComparison.OrdinalIgnoreCase));
            await Assert.That(demandingEdit).Contains("Alice");
            await Assert.That(demandingEdit.Contains("Total: *1*", StringComparison.Ordinal) && demandingEdit.Contains(" 1 ██████████", StringComparison.Ordinal) ||
                              demandingEdit.Contains("Total: *2*", StringComparison.Ordinal) && demandingEdit.Contains(" 2 ██████████", StringComparison.Ordinal)).IsTrue();

            var talkativeEdit = editTexts.Single(t => t.Contains("talkative", StringComparison.OrdinalIgnoreCase));
            await Assert.That(talkativeEdit.Contains("Total: *1*", StringComparison.Ordinal) && talkativeEdit.Contains(" 1 ██████████", StringComparison.Ordinal) ||
                              talkativeEdit.Contains("Total: *2*", StringComparison.Ordinal) && talkativeEdit.Contains(" 2 ██████████", StringComparison.Ordinal)).IsTrue();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task LeaderboardHandlesMaxCounterWithoutOverflowAndPadsEscapedNames()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            var dbFactory = new PooledDbContextFactory<BotDatabase>(BotDatabase.CreateOptions(new SqliteConnectionStringBuilder { DataSource = database }.ToString()));
            await DatabaseStorage.InitializeAsync(dbFactory);
            await using (var seed = await dbFactory.CreateDbContextAsync())
            {
                seed.Groups.Add(new GroupRecord { Id = -100, GrassGrown = long.MaxValue });
                seed.Users.Add(new UserRecord { GroupId = -100, UserId = 1, GrassGrown = long.MaxValue });
                seed.Users.Add(new UserRecord { GroupId = -100, UserId = 2, GrassGrown = long.MaxValue / 2 });
                await seed.SaveChangesAsync();
            }

            EditMessageTextRequest? capturedEdit = null;
            var botClient = new StubBotClient((request, _) => request switch
            {
                SendMessageRequest => Task.FromResult<object?>(new Message { Id = 10 }),
                GetChatMemberRequest { UserId: 1 } => Task.FromResult<object?>(new ChatMemberMember { User = new User { Id = 1, FirstName = @"a`b" } }),
                GetChatMemberRequest { UserId: 2 } => Task.FromResult<object?>(new ChatMemberMember { User = new User { Id = 2, FirstName = "LongName" } }),
                EditMessageTextRequest edit => Task.FromResult<object?>(SetEdit(edit, out capturedEdit)),
                _ => Task.FromResult<object?>(null),
            });

            var handler = new UpdateHandler("bot", new BotOptions(), dbFactory, NullLogger.Instance, botClient);
            var channel = Channel.CreateUnbounded<Update>();
            var chat = new Chat { Id = -100, Type = ChatType.Supergroup };

            await channel.Writer.WriteAsync(new Update
            {
                Id = 1,
                Message = new Message { Id = 1, Chat = chat, From = new User { Id = 1, FirstName = @"a`b" }, Text = "/leaderboard_grass" },
            });
            channel.Writer.Complete();
            await handler.RunAsync(channel.Reader);

            await Assert.That(capturedEdit).IsNotNull();
            await Assert.That(capturedEdit!.Text).Contains(@"a\`b     " + $" {long.MaxValue,10} ██████████");
            await Assert.That(capturedEdit.Text).Contains($"LongName {long.MaxValue / 2,10} ████");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public async Task PersonalAndSystemdCommandsEscapeMarkdownV2AndHandleEmptyPronouns()
    {
        var directory = Path.Combine(Path.GetTempPath(), "cubicbot-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "data.db");
        try
        {
            var dbFactory = new PooledDbContextFactory<BotDatabase>(BotDatabase.CreateOptions(new SqliteConnectionStringBuilder { DataSource = database }.ToString()));
            await DatabaseStorage.InitializeAsync(dbFactory);

            List<SendMessageRequest> sent = [];
            var botClient = new StubBotClient((request, _) =>
            {
                if (request is SendMessageRequest send)
                    sent.Add(send);
                return Task.FromResult<object?>(new Message { Id = sent.Count });
            });

            var chat = new Chat { Id = -100, Type = ChatType.Supergroup };
            var alice = new User { Id = 1, FirstName = "Alice" };
            var bob = new User { Id = 2, FirstName = "Bob" };

            await using (var db = await dbFactory.CreateDbContextAsync())
            {
                var emptyRemoveMsg = new Message { Id = 1, Chat = chat, From = alice, Text = "/remove_pronouns" };
                var emptyRemoveCtx = new CommandContext(await MessageContext.CreateAsync(botClient, emptyRemoveMsg, db), "remove_pronouns", null);
                await Personal.RemovePronounsAsync(emptyRemoveCtx);

                var custom = new Pronouns("a-b", "c_d", "e.f", "g!h", "i\\j");
                emptyRemoveCtx.Personal.SetPronouns(PronounKind.Default, custom);

                var getReplyMsg = new Message
                {
                    Id = 2,
                    Chat = chat,
                    From = bob,
                    Text = "/get_pronouns",
                    ReplyToMessage = new Message { Id = 1, Chat = chat, From = alice, Text = "hi" },
                };
                var getReplyCtx = new CommandContext(await MessageContext.CreateAsync(botClient, getReplyMsg, db), "get_pronouns", null);
                await Personal.GetPronounsAsync(getReplyCtx);

                var systemdMsg = new Message { Id = 3, Chat = chat, From = alice, Text = "/systemctl stop multi-user.target" };
                var systemdCtx = new CommandContext(await MessageContext.CreateAsync(botClient, systemdMsg, db), "systemctl", "stop multi-user.target");
                await Systemd.SystemctlAsync(systemdCtx);

                var anonymousMeMsg = new Message { Id = 4, Chat = chat, From = null, Text = "/me dances" };
                var anonymousMeCtx = new CommandContext(await MessageContext.CreateAsync(botClient, anonymousMeMsg, db), "me", "dances");
                await Common.MeAsync(anonymousMeCtx);
            }

            await Assert.That(sent[0].Text).Contains(@"don't have any pronouns in your list\.");
            await Assert.That(sent[1].Text).Contains(@"a\-b/c\_d/e\.f/g\!h/i\\j");
            await Assert.That(sent[2].Text).StartsWith(@"Target units do not support stopping\.");
            await Assert.That(sent[3].Entities).IsNull();
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(directory, true);
        }
    }

    [Test]
    [Arguments("////", false)]
    [Arguments("a/b/ /d/e", false)]
    [Arguments("xe/xem/xyr/xyrs/xemself", true)]
    public async Task PronounsTryParseRejectsEmptyComponents(string input, bool expected)
    {
        await Assert.That(Pronouns.TryParse(input, out _)).IsEqualTo(expected);
    }

    private static Task<object?> RecordEdit(ConcurrentQueue<EditMessageTextRequest> edits, EditMessageTextRequest edit)
    {
        edits.Enqueue(edit);
        return Task.FromResult<object?>(new Message { Id = edit.MessageId });
    }

    private static Message SetEdit(EditMessageTextRequest edit, out EditMessageTextRequest? target)
    {
        target = edit;
        return new Message { Id = edit.MessageId };
    }

    private sealed class StubBotClient(Func<IRequest, CancellationToken, Task<object?>> handler) : ITelegramBotClient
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
