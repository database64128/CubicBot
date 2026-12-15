using CubicBot.Telegram.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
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
    private Task? _pollUpdatesTask;

    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        (TelegramBotClient bot, CancellationTokenSource cts) = await StartBotAsync(cancellationToken);

        try
        {
            // Disable webhook.
            while (true)
            {
                try
                {
                    await bot.SetWebhook("", cancellationToken: cancellationToken);
                    break;
                }
                catch (RequestException ex)
                {
                    logger.LogWarning(ex, "Failed to disable webhook, retrying in 30 seconds");
                    await Task.Delay(s_startupRetryInterval, cancellationToken);
                }
            }
        }
        catch
        {
            await StopAsync(CancellationToken.None);
            throw;
        }

        _pollUpdatesTask = PollUpdatesAsync(bot, cts.Token);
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
            catch (OperationCanceledException)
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

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        if (Cts is null)
        {
            return;
        }

        try
        {
            await base.StopAsync(cancellationToken);
        }
        finally
        {
            if (_pollUpdatesTask is not null)
            {
                await _pollUpdatesTask.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }
}
