using CubicBot.Telegram.Storage;
using CubicBot.Telegram.Tool;
using CubicBot.Telegram.Utils;
using CubicBot.Telegram.Webhook;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text;
using System.Threading.Channels;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace CubicBot.Telegram.Tests;

public class WebhookSecretTokenTests
{
    [Test]
    public async Task GenerateCreatesValidTokensOfRequestedLength()
    {
        var defaultToken = WebhookSecretToken.Generate();
        await Assert.That(defaultToken.Length).IsEqualTo(WebhookSecretToken.DefaultLength);
        await Assert.That(WebhookSecretToken.IsValid(defaultToken)).IsTrue();

        var minToken = WebhookSecretToken.Generate(WebhookSecretToken.MinLength);
        await Assert.That(minToken.Length).IsEqualTo(WebhookSecretToken.MinLength);
        await Assert.That(WebhookSecretToken.IsValid(minToken)).IsTrue();

        var maxToken = WebhookSecretToken.Generate(WebhookSecretToken.MaxLength);
        await Assert.That(maxToken.Length).IsEqualTo(WebhookSecretToken.MaxLength);
        await Assert.That(WebhookSecretToken.IsValid(maxToken)).IsTrue();

        await Assert.That(() => WebhookSecretToken.Generate(0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => WebhookSecretToken.Generate(257)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    [Arguments("abcXYZ012_-", true)]
    [Arguments("", false)]
    [Arguments("invalid space", false)]
    [Arguments("invalid/slash", false)]
    [Arguments("invalid+plus", false)]
    [Arguments("invalid=eq", false)]
    public async Task IsValidChecksTelegramAlphabetAndLength(string token, bool expected)
    {
        await Assert.That(WebhookSecretToken.IsValid(token)).IsEqualTo(expected);
    }

    [Test]
    public async Task FixedTimeEqualsValidatesExactMatchAndRejectsMismatches()
    {
        var token = WebhookSecretToken.Generate(32);
        var expectedBytes = Encoding.UTF8.GetBytes(token);

        await Assert.That(WebhookSecretToken.FixedTimeEquals(token, expectedBytes)).IsTrue();
        await Assert.That(WebhookSecretToken.FixedTimeEquals(token.AsSpan().Slice(0, token.Length - 1), expectedBytes)).IsFalse();
        await Assert.That(WebhookSecretToken.FixedTimeEquals(token + "a", expectedBytes)).IsFalse();
        await Assert.That(WebhookSecretToken.FixedTimeEquals(new string('é', token.Length), expectedBytes)).IsFalse();

        var flipped = token.ToCharArray();
        flipped[0] = flipped[0] == 'a' ? 'b' : 'a';
        await Assert.That(WebhookSecretToken.FixedTimeEquals(flipped, expectedBytes)).IsFalse();
    }

    [Test]
    public async Task WebhookEndpointEnforcesSecretTokenBeforeDeserializingBody()
    {
        var secret = WebhookSecretToken.Generate(32);
        var updates = Channel.CreateUnbounded<Update>();

        await using var app = await StartTestWebhookAppAsync(
            new WebhookOptions { RoutePattern = "/webhook", SecretToken = secret },
            updates.Writer);

        using var client = CreateClient(app);

        // Missing header -> 401 even with invalid JSON body.
        using (var response = await client.PostAsync("/webhook", new StringContent("not-json", Encoding.UTF8, "application/json")))
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        }

        // Wrong header -> 401.
        using (var request = new HttpRequestMessage(HttpMethod.Post, "/webhook")
        {
            Content = new StringContent("""{"update_id":1}""", Encoding.UTF8, "application/json"),
        })
        {
            request.Headers.Add(WebhookSecretToken.HeaderName, "wrong-secret");
            using var response = await client.SendAsync(request);
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        }

        // Duplicate headers -> 401.
        using (var request = new HttpRequestMessage(HttpMethod.Post, "/webhook")
        {
            Content = new StringContent("""{"update_id":2}""", Encoding.UTF8, "application/json"),
        })
        {
            request.Headers.Add(WebhookSecretToken.HeaderName, secret);
            request.Headers.Add(WebhookSecretToken.HeaderName, secret);
            using var response = await client.SendAsync(request);
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        }

        // Non-matching path -> 404, wrong HTTP method -> 405.
        using (var response = await client.GetAsync("/other"))
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        }

        using (var response = await client.GetAsync("/webhook"))
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.MethodNotAllowed);
        }

        await Assert.That(updates.Reader.TryRead(out _)).IsFalse();

        // Valid header -> 200 and update enqueued.
        using (var request = new HttpRequestMessage(HttpMethod.Post, "/webhook")
        {
            Content = new StringContent("""{"update_id":42}""", Encoding.UTF8, "application/json"),
        })
        {
            request.Headers.Add(WebhookSecretToken.HeaderName, secret);
            using var response = await client.SendAsync(request);
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        }

        var received = await updates.Reader.ReadAsync();
        await Assert.That(received.Id).IsEqualTo(42);
    }

    [Test]
    public async Task WebhookEndpointAllowsRequestsWhenSecretTokenNotConfigured()
    {
        var updates = Channel.CreateUnbounded<Update>();

        await using var app = await StartTestWebhookAppAsync(
            new WebhookOptions { RoutePattern = "/webhook", SecretToken = null },
            updates.Writer);

        using var client = CreateClient(app);
        using var response = await client.PostAsync("/webhook", new StringContent("""{"update_id":7}""", Encoding.UTF8, "application/json"));
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);

        var received = await updates.Reader.ReadAsync();
        await Assert.That(received.Id).IsEqualTo(7);
    }

    [Test]
    public async Task WebhookEndpointRejectsInvalidConfiguredSecretToken()
    {
        var builder = WebApplication.CreateSlimBuilder();
        await using var app = builder.Build();
        var options = new WebhookOptions { RoutePattern = "/", SecretToken = "invalid token!" };

        await Assert.That(() => app.MapTelegramWebhook(options)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task WebhookBotServiceValidatesUrlAndSecretTokenOnStart()
    {
        var dbFactory = new PooledDbContextFactory<BotDatabase>(BotDatabase.CreateOptions("Data Source=:memory:"));
        using var httpClientFactory = new DummyHttpClientFactory();
        var lifetime = new DummyHostApplicationLifetime();

        using var missingUrlService = new WebhookBotService(
            NullLogger<WebhookBotService>.Instance,
            Options.Create(new BotOptions { BotToken = "123:token" }),
            Options.Create(new WebhookOptions { Url = "" }),
            dbFactory,
            httpClientFactory,
            lifetime);
        await Assert.That(async () => await missingUrlService.StartAsync(CancellationToken.None)).Throws<InvalidOperationException>();

        using var invalidTokenService = new WebhookBotService(
            NullLogger<WebhookBotService>.Instance,
            Options.Create(new BotOptions { BotToken = "123:token" }),
            Options.Create(new WebhookOptions { Url = "https://example.com/webhook", SecretToken = "bad token!" }),
            dbFactory,
            httpClientFactory,
            lifetime);
        await Assert.That(async () => await invalidTokenService.StartAsync(CancellationToken.None)).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task ToolCliGeneratesValidWebhookSecretTokens()
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var root = ToolCli.CreateRootCommand(stdout, stderr);

        var defaultExit = await root.Parse(["webhook", "generate-secret-token"]).InvokeAsync();
        await Assert.That(defaultExit).IsEqualTo(0);
        var defaultToken = stdout.ToString().Trim();
        await Assert.That(defaultToken.Length).IsEqualTo(WebhookSecretToken.DefaultLength);
        await Assert.That(WebhookSecretToken.IsValid(defaultToken)).IsTrue();

        stdout.GetStringBuilder().Clear();
        var customExit = await root.Parse(["webhook", "generate-secret-token", "--length", "32"]).InvokeAsync();
        await Assert.That(customExit).IsEqualTo(0);
        var customToken = stdout.ToString().Trim();
        await Assert.That(customToken.Length).IsEqualTo(32);
        await Assert.That(WebhookSecretToken.IsValid(customToken)).IsTrue();

        stdout.GetStringBuilder().Clear();
        var shortFlagExit = await root.Parse(["webhook", "generate-secret-token", "-l", "256"]).InvokeAsync();
        await Assert.That(shortFlagExit).IsEqualTo(0);
        var maxToken = stdout.ToString().Trim();
        await Assert.That(maxToken.Length).IsEqualTo(256);
        await Assert.That(WebhookSecretToken.IsValid(maxToken)).IsTrue();

        var invalidLow = root.Parse(["webhook", "generate-secret-token", "--length", "0"]);
        await Assert.That(invalidLow.Errors.Count).IsGreaterThan(0);

        var invalidHigh = root.Parse(["webhook", "generate-secret-token", "--length", "257"]);
        await Assert.That(invalidHigh.Errors.Count).IsGreaterThan(0);
    }

    private static async Task<WebApplication> StartTestWebhookAppAsync(WebhookOptions options, ChannelWriter<Update> updateWriter)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.ConfigureTelegramBot<JsonOptions>(opt => opt.SerializerOptions);

        var app = builder.Build();
        app.MapTelegramWebhook(options, async (Update update, CancellationToken ct) =>
        {
            await updateWriter.WriteAsync(update, ct);
            return TypedResults.Ok();
        });

        await app.StartAsync();
        return app;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new HttpClient { BaseAddress = new Uri(address) };
    }

    private sealed class DummyHttpClientFactory : IHttpClientFactory, IDisposable
    {
        private readonly HttpClient _client = new();
        public HttpClient CreateClient(string name) => _client;
        public void Dispose() => _client.Dispose();
    }

    private sealed class DummyHostApplicationLifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => CancellationToken.None;
        public CancellationToken ApplicationStopped => CancellationToken.None;
        public void StopApplication() { }
    }
}
