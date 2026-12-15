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

    protected CancellationTokenSource? Cts { get; private set; }
    private Task? _handleUpdatesTask;

    public virtual Task StartAsync(CancellationToken cancellationToken) => StartBotAsync(cancellationToken);

    protected async Task<(TelegramBotClient, CancellationTokenSource)> StartBotAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.BotToken))
            throw new InvalidOperationException("Bot token is not configured. Set 'Bot:BotToken' in appsettings.json, environment variables (Bot__BotToken), or command-line arguments.");

        await DatabaseStorage.InitializeAsync(_dbFactory, cancellationToken);

        TelegramBotClientOptions options = new(_options.BotToken)
        {
            RetryCount = 7,
        };
        TelegramBotClient bot = new(options, _httpClient);
        User me;

        while (true)
        {
            try
            {
                me = await bot.GetMe(cancellationToken);
                break;
            }
            catch (RequestException ex)
            {
                _logger.LogWarning(ex, "Failed to get bot info, retrying in 30 seconds");
                await Task.Delay(s_startupRetryInterval, cancellationToken);
            }
        }

        if (string.IsNullOrEmpty(me.Username))
            throw new InvalidOperationException("Bot username is null or empty.");

        var updateHandler = new UpdateHandler(me.Username, _options, _dbFactory, _logger, bot);

        while (true)
        {
            try
            {
                await updateHandler.RegisterCommandsAsync(cancellationToken);
                break;
            }
            catch (RequestException ex)
            {
                _logger.LogWarning(ex, "Failed to register commands, retrying in 30 seconds");
                await Task.Delay(s_startupRetryInterval, cancellationToken);
            }
        }

        LogStartedBot(me.Username, me.Id);

        Cts = new CancellationTokenSource();
        _handleUpdatesTask = updateHandler.RunAsync(_updateReader, Cts.Token);
        _ = _handleUpdatesTask.ContinueWith(t =>
        {
            _logger.LogCritical(t.Exception, "Update processing stopped; stopping the bot");
            UpdateWriter.TryComplete(t.Exception);
            _lifetime.StopApplication();
        }, TaskContinuationOptions.OnlyOnFaulted);

        return (bot, Cts);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Started Telegram bot: @{BotUsername} ({BotId})")]
    private partial void LogStartedBot(string botUsername, long botId);

    protected static readonly TimeSpan s_startupRetryInterval = TimeSpan.FromSeconds(30);

    public virtual async Task StopAsync(CancellationToken cancellationToken)
    {
        if (Cts is null)
        {
            return;
        }

        UpdateWriter.TryComplete();

        try
        {
            await Cts.CancelAsync();
        }
        finally
        {
            if (_handleUpdatesTask is not null)
            {
                await _handleUpdatesTask.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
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
            Cts?.Dispose();
        }
    }
}
