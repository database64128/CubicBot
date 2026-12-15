using CubicBot.Telegram.Storage;
using CubicBot.Telegram.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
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

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.Url))
            throw new InvalidOperationException("Webhook URL is not configured. Set 'Webhook:Url' in appsettings.json, environment variables (Webhook__Url), or command-line arguments.");

        string? secretToken = null;
        if (!string.IsNullOrEmpty(_options.SecretToken))
        {
            if (!WebhookSecretToken.IsValid(_options.SecretToken))
            {
                throw new InvalidOperationException(
                    $"Webhook secret token must be {WebhookSecretToken.MinLength} to {WebhookSecretToken.MaxLength} characters long and contain only A-Z, a-z, 0-9, '_', and '-'.");
            }

            secretToken = _options.SecretToken;
        }
        else
        {
            logger.LogWarning("Webhook secret token is not configured. Incoming webhook requests will not be authenticated. Generate one with 'cubic-bot-telegram-tool webhook generate-secret-token' and set 'Webhook:SecretToken'.");
        }

        (TelegramBotClient bot, CancellationTokenSource _) = await StartBotAsync(cancellationToken);

        try
        {
            // Enable webhook.
            while (true)
            {
                try
                {
                    await bot.SetWebhook(
                        _options.Url,
                        allowedUpdates: [UpdateType.Message],
                        secretToken: secretToken,
                        cancellationToken: cancellationToken);
                    break;
                }
                catch (RequestException ex)
                {
                    logger.LogWarning(ex, "Failed to enable webhook, retrying in 30 seconds");
                    await Task.Delay(s_startupRetryInterval, cancellationToken);
                }
            }
        }
        catch
        {
            await StopAsync(CancellationToken.None);
            throw;
        }
    }
}
