using CubicBot.Telegram.Storage;
using CubicBot.Telegram.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram.Webhook;

public sealed partial class WebhookBotService(
    ILogger<WebhookBotService> logger,
    IOptions<BotOptions> botOptions,
    IOptions<WebhookOptions> options,
    IDbContextFactory<BotDatabase> dbFactory,
    IHttpClientFactory httpClientFactory,
    IHostApplicationLifetime lifetime) : BotService(logger, botOptions, dbFactory, httpClientFactory.CreateClient(), lifetime)
{
    private readonly WebhookOptions _options = options.Value;
    private string? _secretToken;

    protected override void ValidateOptions()
    {
        if (string.IsNullOrWhiteSpace(_options.Url))
            throw new InvalidOperationException("Webhook URL is not configured. Set 'Webhook:Url' in appsettings.json, environment variables (Webhook__Url), or command-line arguments.");

        if (!string.IsNullOrEmpty(_options.SecretToken))
        {
            if (!WebhookSecretToken.IsValid(_options.SecretToken))
            {
                throw new InvalidOperationException(
                    $"Webhook secret token must be {WebhookSecretToken.MinLength} to {WebhookSecretToken.MaxLength} characters long and contain only A-Z, a-z, 0-9, '_', and '-'.");
            }

            _secretToken = _options.SecretToken;
        }
        else
        {
            _secretToken = null;
            logger.LogWarning("Webhook secret token is not configured. Incoming webhook requests will not be authenticated. Generate one with 'cubic-bot-telegram-tool webhook generate-secret-token' and set 'Webhook:SecretToken'.");
        }

        base.ValidateOptions();
    }

    protected override Task RunBotAsync(ITelegramBotClient botClient, CancellationToken cancellationToken) =>
        // Enable webhook.
        RetryTelegramRequestAsync(
            ct => botClient.SetWebhook(
                _options.Url,
                allowedUpdates: [UpdateType.Message],
                secretToken: _secretToken,
                cancellationToken: ct),
            "Failed to enable webhook",
            cancellationToken);
}
