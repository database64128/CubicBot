using CubicBot.Telegram.Utils;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Collections.Frozen;
using System.Collections.ObjectModel;

namespace CubicBot.Telegram.Commands;

public sealed partial class CommandsDispatch : IDispatch
{
    private readonly BotOptions _options;
    private readonly string _botUsername;
    private readonly ILogger _logger;
    private readonly FrozenDictionary<string, CubicBotCommand> _commandDict;

    public ReadOnlyCollection<CubicBotCommand> Commands { get; }

    public CommandsDispatch(BotOptions options, IDbContextFactory<BotDatabase> dbFactory, string botUsername, ILogger logger)
    {
        _options = options;
        _botUsername = botUsername;
        _logger = logger;

        var commands = new List<CubicBotCommand>();

        if (options.Commands.EnablePersonal)
            Personal.AddCommands(commands);

        if (options.Commands.EnableCommon)
            Common.AddCommands(commands);

        if (options.Commands.EnableDice)
            Dice.AddCommands(commands);

        if (options.Commands.EnableConsentNotNeeded)
            ConsentNotNeeded.AddCommands(commands);

        if (options.Commands.EnableNonVegan)
            NonVegan.AddCommands(commands);

        if (options.Commands.EnableLawEnforcement)
            LawEnforcement.AddCommands(commands);

        if (options.Commands.EnablePublicServices)
            PublicServices.AddCommands(commands);

        if (options.Commands.EnableChinese)
            Chinese.AddCommands(commands);

        if (options.Commands.EnableChineseTasks)
            ChineseTasks.AddCommands(commands);

        if (options.Commands.EnableSystemd)
            Systemd.AddCommands(commands);

        if (options.EnableStats)
        {
            _ = new QueryStats(options, dbFactory, commands);
            _ = new Controls(options, commands);
        }

        Commands = commands.AsReadOnly();
        _commandDict = commands.ToFrozenDictionary(x => x.Command);
    }

    public Task HandleAsync(MessageContext messageContext, CancellationToken cancellationToken = default)
    {
        var (command, argument) = ChatHelper.ParseMessageIntoCommandAndArgument(messageContext.Text, _botUsername);
        if (command is null)
        {
            return Task.CompletedTask;
        }

        LogHandlingCommand(command, argument);

        if (_commandDict.TryGetValue(command, out var botCommand))
        {
            var commandContext = new CommandContext(messageContext, command, argument);

            if (_options.EnableStats && _options.Stats.EnableCommandStats)
            {
                CountCommandsHandled(commandContext);
                botCommand.StatsCollector?.Invoke(commandContext);

                var handleTask = botCommand.HandlerAsync(commandContext, cancellationToken);
                if (botCommand.StatsCollectorAsync is not null)
                {
                    return Task.WhenAll(handleTask, botCommand.StatsCollectorAsync(commandContext, cancellationToken));
                }

                return handleTask;
            }

            return botCommand.HandlerAsync(commandContext, cancellationToken);
        }

        return Task.CompletedTask;
    }

    private static void CountCommandsHandled(CommandContext commandContext)
    {
        commandContext.Actor.CommandsHandled++;

        if (commandContext.Group is GroupRecord groupData)
            groupData.CommandsHandled++;
    }

    [LoggerMessage(Level = LogLevel.Trace, Message = "Handling command {Command} with argument {Argument}")]
    private partial void LogHandlingCommand(string command, string? argument);
}
