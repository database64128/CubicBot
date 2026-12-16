using CubicBot.Telegram.LongPolling;
using CubicBot.Telegram.Storage;
using CubicBot.Telegram.Webhook;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Telegram.Bot.Types;

namespace CubicBot.Telegram.Tests;

public class BotServiceLifecycleTests
{
    private const string ValidBotToken = "123456:valid-test-token";

    [Test]
    public async Task StartAsyncReturnsEarlyWhileTelegramIsUnreachableAndStopAsyncCancelsStartup()
    {
        using var tempDir = new TempDirectory();
        var dbFactory = CreateDbFactory(tempDir.GetFilePath("data.db"));

        var getMeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var getMeCanceled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/getMe", StringComparison.Ordinal) == true)
            {
                getMeStarted.TrySetResult();
                try
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                }
                catch (OperationCanceledException)
                {
                    getMeCanceled.TrySetResult();
                    throw;
                }
            }

            throw new InvalidOperationException($"Unexpected request: {request.RequestUri}");
        });
        using var httpClientFactory = new StubHttpClientFactory(handler);
        var lifetime = new RecordingHostApplicationLifetime();

        using var service = new LongPollingBotService(
            NullLogger<LongPollingBotService>.Instance,
            Options.Create(new BotOptions { BotToken = ValidBotToken }),
            dbFactory,
            httpClientFactory,
            lifetime);

        // StartAsync must return without waiting for getMe.
        await service.StartAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await getMeStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // StopAsync must cancel the pending Telegram startup cleanly without triggering StopApplication.
        await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await getMeCanceled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.That(lifetime.StopApplicationCalled).IsFalse();
    }

    [Test]
    public async Task StartAsyncValidatesBotTokenAndDatabaseBeforeReturning()
    {
        using var tempDir = new TempDirectory();
        var dbFactory = CreateDbFactory(tempDir.GetFilePath("data.db"));
        using var handler = new StubHttpMessageHandler((_, _) => throw new InvalidOperationException("Should not call Telegram during validation"));
        using var httpClientFactory = new StubHttpClientFactory(handler);
        var lifetime = new RecordingHostApplicationLifetime();

        using var emptyTokenService = new LongPollingBotService(
            NullLogger<LongPollingBotService>.Instance,
            Options.Create(new BotOptions { BotToken = "" }),
            dbFactory,
            httpClientFactory,
            lifetime);
        await Assert.That(async () => await emptyTokenService.StartAsync(CancellationToken.None)).Throws<InvalidOperationException>();

        using var malformedTokenService = new LongPollingBotService(
            NullLogger<LongPollingBotService>.Instance,
            Options.Create(new BotOptions { BotToken = "not-a-valid-token" }),
            dbFactory,
            httpClientFactory,
            lifetime);
        await Assert.That(async () => await malformedTokenService.StartAsync(CancellationToken.None)).Throws<ArgumentException>();

        // Unmigrated data.json alongside a non-existent database should fail fast in StartAsync.
        File.WriteAllText(tempDir.GetFilePath("data.json"), "{}");
        var unmigratedDbFactory = CreateDbFactory(tempDir.GetFilePath("unmigrated.db"));
        using var unmigratedService = new LongPollingBotService(
            NullLogger<LongPollingBotService>.Instance,
            Options.Create(new BotOptions { BotToken = ValidBotToken }),
            unmigratedDbFactory,
            httpClientFactory,
            lifetime);
        await Assert.That(async () => await unmigratedService.StartAsync(CancellationToken.None)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task WebhookBotServiceCompletesStartupInBackgroundAndProcessesBufferedUpdates()
    {
        using var tempDir = new TempDirectory();
        var dbFactory = CreateDbFactory(tempDir.GetFilePath("data.db"));

        var allowGetMe = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var setWebhookCompleted = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sendMessageCompleted = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var methods = new ConcurrentQueue<string>();

        using var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            var method = GetTelegramMethod(request);
            methods.Enqueue(method);
            var body = request.Content is not null ? await request.Content.ReadAsStringAsync(ct) : "";

            switch (method)
            {
                case "getMe":
                    await allowGetMe.Task.WaitAsync(ct);
                    return JsonOk("""{"id":123456,"is_bot":true,"first_name":"Cubic","username":"cubic_test_bot"}""");
                case "setMyCommands":
                    return JsonOk("true");
                case "setWebhook":
                    setWebhookCompleted.TrySetResult(body);
                    return JsonOk("true");
                case "sendMessage":
                    sendMessageCompleted.TrySetResult(body);
                    return JsonOk("""{"message_id":99,"date":1700000000,"chat":{"id":42,"type":"private"},"text":"ok"}""");
                default:
                    throw new InvalidOperationException($"Unexpected Telegram API call: {method}");
            }
        });
        using var httpClientFactory = new StubHttpClientFactory(handler);
        var lifetime = new RecordingHostApplicationLifetime();

        using var service = new WebhookBotService(
            NullLogger<WebhookBotService>.Instance,
            Options.Create(new BotOptions { BotToken = ValidBotToken }),
            Options.Create(new WebhookOptions { Url = "https://example.com/webhook", SecretToken = "secret_token_123" }),
            dbFactory,
            httpClientFactory,
            lifetime);

        await service.StartAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));

        // Enqueue an update before Telegram startup finishes; it should be processed once startup completes.
        await service.UpdateWriter.WriteAsync(CreateCommandUpdate(1, "/thanks"));

        allowGetMe.TrySetResult();

        var setWebhookBody = await setWebhookCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.That(setWebhookBody).Contains("https://example.com/webhook");
        await Assert.That(setWebhookBody).Contains("secret_token_123");

        await sendMessageCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.That(lifetime.StopApplicationCalled).IsFalse();
        await Assert.That(methods.Contains("setMyCommands")).IsTrue();
    }

    [Test]
    public async Task LongPollingBotServiceCompletesStartupInBackgroundAndPollsUpdates()
    {
        using var tempDir = new TempDirectory();
        var dbFactory = CreateDbFactory(tempDir.GetFilePath("data.db"));

        var allowGetMe = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var setWebhookDisabled = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sendMessageCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var getUpdatesCount = 0;

        using var handler = new StubHttpMessageHandler(async (request, ct) =>
        {
            var method = GetTelegramMethod(request);
            var body = request.Content is not null ? await request.Content.ReadAsStringAsync(ct) : "";

            switch (method)
            {
                case "getMe":
                    await allowGetMe.Task.WaitAsync(ct);
                    return JsonOk("""{"id":123456,"is_bot":true,"first_name":"Cubic","username":"cubic_test_bot"}""");
                case "setMyCommands":
                    return JsonOk("true");
                case "setWebhook":
                    setWebhookDisabled.TrySetResult(body);
                    return JsonOk("true");
                case "getUpdates":
                    if (Interlocked.Increment(ref getUpdatesCount) == 1)
                    {
                        return JsonOk("""[{"update_id":10,"message":{"message_id":1,"date":1700000000,"chat":{"id":42,"type":"private"},"from":{"id":7,"is_bot":false,"first_name":"Alice"},"text":"/thanks"}}]""");
                    }

                    await Task.Delay(Timeout.InfiniteTimeSpan, ct);
                    return JsonOk("[]");
                case "sendMessage":
                    sendMessageCompleted.TrySetResult();
                    return JsonOk("""{"message_id":100,"date":1700000000,"chat":{"id":42,"type":"private"},"text":"ok"}""");
                default:
                    throw new InvalidOperationException($"Unexpected Telegram API call: {method}");
            }
        });
        using var httpClientFactory = new StubHttpClientFactory(handler);
        var lifetime = new RecordingHostApplicationLifetime();

        using var service = new LongPollingBotService(
            NullLogger<LongPollingBotService>.Instance,
            Options.Create(new BotOptions { BotToken = ValidBotToken }),
            dbFactory,
            httpClientFactory,
            lifetime);

        await service.StartAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        allowGetMe.TrySetResult();

        var setWebhookBody = await setWebhookDisabled.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.That(setWebhookBody).Contains("""
            "url":""
            """.Trim());

        await sendMessageCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await Assert.That(lifetime.StopApplicationCalled).IsFalse();
    }

    [Test]
    public async Task FatalBackgroundStartupErrorStopsApplicationAndCompletesUpdateWriter()
    {
        using var tempDir = new TempDirectory();
        var dbFactory = CreateDbFactory(tempDir.GetFilePath("data.db"));

        using var handler = new StubHttpMessageHandler((request, _) =>
        {
            if (GetTelegramMethod(request) == "getMe")
            {
                return Task.FromResult(JsonOk("""{"id":123456,"is_bot":true,"first_name":"Cubic"}"""));
            }

            throw new InvalidOperationException($"Unexpected request: {request.RequestUri}");
        });
        using var httpClientFactory = new StubHttpClientFactory(handler);
        var lifetime = new RecordingHostApplicationLifetime();

        using var service = new LongPollingBotService(
            NullLogger<LongPollingBotService>.Instance,
            Options.Create(new BotOptions { BotToken = ValidBotToken }),
            dbFactory,
            httpClientFactory,
            lifetime);

        await service.StartAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
        await lifetime.StopRequested.WaitAsync(TimeSpan.FromSeconds(5));

        await Assert.That(service.UpdateWriter.TryWrite(new Update())).IsFalse();
        await service.StopAsync(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static PooledDbContextFactory<BotDatabase> CreateDbFactory(string dbPath) =>
        new(BotDatabase.CreateOptions($"Data Source={dbPath};Pooling=False"));

    private static string GetTelegramMethod(HttpRequestMessage request)
    {
        var path = request.RequestUri?.AbsolutePath ?? "";
        var slashIndex = path.LastIndexOf('/');
        return slashIndex >= 0 ? path[(slashIndex + 1)..] : path;
    }

    private static HttpResponseMessage JsonOk(string resultJson) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent($$"""{"ok":true,"result":{{resultJson}}}""", Encoding.UTF8, "application/json"),
        };

    private static Update CreateCommandUpdate(int updateId, string text) =>
        new()
        {
            Id = updateId,
            Message = new Message
            {
                Id = updateId,
                Date = DateTime.UtcNow,
                Chat = new Chat { Id = 42, Type = global::Telegram.Bot.Types.Enums.ChatType.Private },
                From = new User { Id = 7, IsBot = false, FirstName = "Alice" },
                Text = text,
            },
        };

    private sealed class StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory, IDisposable
    {
        private readonly HttpClient _client = new(handler, disposeHandler: false);
        public HttpClient CreateClient(string name) => _client;
        public void Dispose() => _client.Dispose();
    }

    private sealed class RecordingHostApplicationLifetime : IHostApplicationLifetime
    {
        private readonly TaskCompletionSource _stopRequested = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public bool StopApplicationCalled => _stopRequested.Task.IsCompleted;
        public Task StopRequested => _stopRequested.Task;

        public void StopApplication() => _stopRequested.TrySetResult();
    }

    private sealed class TempDirectory : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"cubicbot-lifecycle-tests-{Guid.NewGuid():N}");

        public TempDirectory() => Directory.CreateDirectory(Path);

        public string GetFilePath(string name) => System.IO.Path.Combine(Path, name);

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                    Directory.Delete(Path, recursive: true);
            }
            catch
            {
                // Ignore temp cleanup races on Windows.
            }
        }
    }
}
