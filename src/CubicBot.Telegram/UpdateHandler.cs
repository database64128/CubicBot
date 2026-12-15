using CubicBot.Telegram.Commands;
using CubicBot.Telegram.Stats;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Collections.ObjectModel;
using System.Threading.Channels;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace CubicBot.Telegram;

public sealed partial class UpdateHandler
{
    private const int MaxDegreeOfParallelism = 16;

    private readonly IDbContextFactory<BotDatabase> _dbFactory;
    private readonly ILogger _logger;
    private readonly ITelegramBotClient _botClient;
    private readonly List<IDispatch> _dispatches = [];
    private readonly ReadOnlyCollection<CubicBotCommand> _commands;
    private readonly SemaphoreSlim _dbLock = new(1, 1);

    public UpdateHandler(
        string botUsername,
        BotOptions options,
        IDbContextFactory<BotDatabase> dbFactory,
        ILogger logger,
        ITelegramBotClient botClient)
    {
        _dbFactory = dbFactory;
        _logger = logger;
        _botClient = botClient;

        if (options.EnableStats)
        {
            StatsDispatch statsDispatch = new(options.Stats);
            _dispatches.Add(statsDispatch);
        }

        if (options.EnableCommands)
        {
            CommandsDispatch commandsDispatch = new(options, dbFactory, botUsername, logger);
            _commands = commandsDispatch.Commands;
            _dispatches.Add(commandsDispatch);
        }
        else
        {
            _commands = [];
        }
    }

    public async Task RegisterCommandsAsync(CancellationToken cancellationToken = default)
    {
        if (_commands.Count > 0)
        {
            await _botClient.SetMyCommands(_commands, cancellationToken: cancellationToken);
            LogRegisteredCommands(_commands.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Registered {CommandCount} bot commands")]
    private partial void LogRegisteredCommands(int commandCount);

    public Task RunAsync(ChannelReader<Update> reader, CancellationToken cancellationToken = default) =>
        Parallel.ForEachAsync(
            reader.ReadAllAsync(cancellationToken),
            new ParallelOptions
            {
                MaxDegreeOfParallelism = MaxDegreeOfParallelism,
                CancellationToken = cancellationToken,
            },
            async (update, ct) =>
            {
                LogReceivedUpdate(update.Id);

                if (update.Message is Message message)
                {
                    await HandleMessageAsync(message, ct);
                }
            });

    private async Task HandleMessageAsync(Message message, CancellationToken cancellationToken)
    {
        List<Task> replyTasks = [with(_dispatches.Count)];
        var saveCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Serialize the short-lived DB load, synchronous stat/pronoun mutations, and SaveChangesAsync
        // so concurrent messages in the same chat never lose updates or hit SQLite write contention,
        // while slow Telegram API calls are awaited concurrently outside the lock.
        await _dbLock.WaitAsync(cancellationToken);
        try
        {
            await using var database = await _dbFactory.CreateDbContextAsync(cancellationToken);
            var messageContext = await MessageContext.CreateAsync(_botClient, message, database, saveCompletion.Task, cancellationToken);

            foreach (var dispatch in _dispatches)
            {
                replyTasks.Add(DispatchAsync(dispatch, messageContext, cancellationToken));
            }

            await database.SaveChangesAsync(CancellationToken.None);
            saveCompletion.TrySetResult();
        }
        catch (Exception ex)
        {
            saveCompletion.TrySetException(ex);
            throw;
        }
        finally
        {
            saveCompletion.TrySetCanceled();
            _dbLock.Release();
        }

        await Task.WhenAll(replyTasks);
    }

    private async Task DispatchAsync(IDispatch dispatch, MessageContext context, CancellationToken cancellationToken)
    {
        try
        {
            await dispatch.HandleAsync(context, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFailedToHandleUpdate(ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Trace, Message = "Received update with ID {UpdateId}")]
    private partial void LogReceivedUpdate(int updateId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to handle update")]
    private partial void LogFailedToHandleUpdate(Exception ex);
}
