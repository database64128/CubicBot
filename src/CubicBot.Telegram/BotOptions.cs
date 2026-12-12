using CubicBot.Telegram.Commands;
using CubicBot.Telegram.Stats;

namespace CubicBot.Telegram;

public sealed class BotOptions
{
    public const string SectionName = "Bot";

    /// <summary>
    /// Gets or sets the Telegram bot token.
    /// </summary>
    public string BotToken { get; set; } = "";

    /// <summary>
    /// Gets or sets whether to enable commands.
    /// Disabling this overrides the commands config.
    /// </summary>
    public bool EnableCommands { get; set; } = true;

    /// <summary>
    /// Gets or sets whether to enable stats.
    /// Disabling this overrides the stats config.
    /// </summary>
    public bool EnableStats { get; set; } = true;

    /// <summary>
    /// Gets or sets the options for commands.
    /// </summary>
    public CommandsOptions Commands { get; set; } = new();

    /// <summary>
    /// Gets or sets the options for stats.
    /// </summary>
    public StatsOptions Stats { get; set; } = new();
}
