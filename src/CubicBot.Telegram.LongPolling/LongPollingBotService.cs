using CubicBot.Telegram.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram.LongPolling;

public sealed partial class LongPollingBotService(
    ILogger<LongPollingBotService> logger,
    IOptions<BotOptions> botOptions,
    IDbContextFactory<BotDatabase> dbFactory,
    IHttpClientFactory httpClientFactory,
    IHostApplicationLifetime lifetime) : BotService(logger, botOptions, dbFactory, httpClientFactory.CreateClient(), lifetime)
{
    protected override async Task RunBotAsync(ITelegramBotClient botClient, CancellationToken cancellationToken)
    {
        // Disable webhook.
        await RetryTelegramRequestAsync(
            ct => botClient.SetWebhook("", cancellationToken: ct),
            "Failed to disable webhook",
            cancellationToken);

        await PollUpdatesAsync(botClient, cancellationToken);
    }

    private async Task PollUpdatesAsync(ITelegramBotClient botClient, CancellationToken cancellationToken = default)
    {
        int? offset = null;

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                Update[] updates = await botClient.GetUpdates(offset, allowedUpdates: [UpdateType.Message], cancellationToken: cancellationToken);

                if (updates.Length > 0)
                {
                    offset = updates[^1].Id + 1;

                    foreach (Update update in updates)
                    {
                        await UpdateWriter.WriteAsync(update, cancellationToken);
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                LogFailedToGetUpdates(ex);

                try
                {
                    await Task.Delay(s_getUpdatesRetryInterval, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }
    }

    private static readonly TimeSpan s_getUpdatesRetryInterval = TimeSpan.FromSeconds(5);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to get updates")]
    private partial void LogFailedToGetUpdates(Exception ex);
}
