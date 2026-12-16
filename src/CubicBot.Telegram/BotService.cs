using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Threading.Channels;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;

namespace CubicBot.Telegram;

public abstract partial class BotService : IHostedService, IDisposable
{
    private readonly ILogger<BotService> _logger;
    private readonly BotOptions _options;
    private readonly IDbContextFactory<BotDatabase> _dbFactory;
    private readonly HttpClient _httpClient;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ChannelReader<Update> _updateReader;

    public BotService(
        ILogger<BotService> logger,
        IOptions<BotOptions> options,
        IDbContextFactory<BotDatabase> dbFactory,
        HttpClient httpClient,
        IHostApplicationLifetime lifetime)
    {
        _logger = logger;
        _options = options.Value;
        _dbFactory = dbFactory;
        _httpClient = httpClient;
        _lifetime = lifetime;
        Channel<Update> updateChannel = Channel.CreateBounded<Update>(new BoundedChannelOptions(64));
        _updateReader = updateChannel.Reader;
        UpdateWriter = updateChannel.Writer;
    }

    public ChannelWriter<Update> UpdateWriter { get; }

    private CancellationTokenSource? _cts;
    private Task? _runTask;

    protected virtual void ValidateOptions()
    {
        if (string.IsNullOrWhiteSpace(_options.BotToken))
            throw new InvalidOperationException("Bot token is not configured. Set 'Bot:BotToken' in appsettings.json, environment variables (Bot__BotToken), or command-line arguments.");
    }

    public virtual async Task StartAsync(CancellationToken cancellationToken)
    {
        ValidateOptions();

        TelegramBotClientOptions options = new(_options.BotToken)
        {
            RetryCount = 7,
        };
        TelegramBotClient bot = new(options, _httpClient);

        await DatabaseStorage.InitializeAsync(_dbFactory, cancellationToken);

        _cts = new CancellationTokenSource();
        _runTask = Task.Run(() => RunAsync(bot, _cts.Token));
    }

    protected virtual Task RunBotAsync(ITelegramBotClient botClient, CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task RunAsync(TelegramBotClient bot, CancellationToken stoppingToken)
    {
        try
        {
            User me = await RetryTelegramRequestAsync(
                ct => bot.GetMe(ct),
                "Failed to get bot info",
                stoppingToken);

            if (string.IsNullOrEmpty(me.Username))
                throw new InvalidOperationException("Bot username is null or empty.");

            var updateHandler = new UpdateHandler(me.Username, _options, _dbFactory, _logger, bot);

            await RetryTelegramRequestAsync(
                updateHandler.RegisterCommandsAsync,
                "Failed to register commands",
                stoppingToken);

            LogStartedBot(me.Username, me.Id);

            using var runCts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            Task handleUpdatesTask = RunAndCancelOnFaultAsync(() => updateHandler.RunAsync(_updateReader, runCts.Token), runCts);
            Task botTask = RunAndCancelOnFaultAsync(() => RunBotAsync(bot, runCts.Token), runCts);

            await Task.WhenAll(handleUpdatesTask, botTask);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Bot execution stopped; stopping the bot");
            UpdateWriter.TryComplete(ex);
            _lifetime.StopApplication();
        }
    }

    private static async Task RunAndCancelOnFaultAsync(Func<Task> action, CancellationTokenSource cts)
    {
        try
        {
            await action();
        }
        catch (Exception)
        {
            if (!cts.IsCancellationRequested)
            {
                await cts.CancelAsync();
            }

            throw;
        }
    }

    protected async Task<T> RetryTelegramRequestAsync<T>(Func<CancellationToken, Task<T>> action, string failureMessage, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                return await action(cancellationToken);
            }
            catch (RequestException ex)
            {
                LogTelegramRequestFailed(ex, failureMessage);
                await Task.Delay(s_startupRetryInterval, cancellationToken);
            }
        }
    }

    protected async Task RetryTelegramRequestAsync(Func<CancellationToken, Task> action, string failureMessage, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await action(cancellationToken);
                return;
            }
            catch (RequestException ex)
            {
                LogTelegramRequestFailed(ex, failureMessage);
                await Task.Delay(s_startupRetryInterval, cancellationToken);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Started Telegram bot: @{BotUsername} ({BotId})")]
    private partial void LogStartedBot(string botUsername, long botId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{FailureMessage}, retrying in 30 seconds")]
    private partial void LogTelegramRequestFailed(Exception ex, string failureMessage);

    protected static readonly TimeSpan s_startupRetryInterval = TimeSpan.FromSeconds(30);

    public virtual async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_cts is null)
        {
            return;
        }

        UpdateWriter.TryComplete();

        try
        {
            await _cts.CancelAsync();
        }
        finally
        {
            if (_runTask is not null)
            {
                await _runTask.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts?.Dispose();
        }
    }
}
