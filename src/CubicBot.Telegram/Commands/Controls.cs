using CubicBot.Telegram.Utils;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram.Commands;

public sealed class Controls
{
    public Controls(BotOptions options, List<CubicBotCommand> commands)
    {
        if (options.Stats.EnableParenthesisEnclosure)
        {
            commands.Add(new("toggle_pea", "🔘 Toggle Parenthesis Enclosure Assurance in this chat.", ToggleParenthesisEnclosureAssuranceAsync));
        }
    }

    public static Task ToggleParenthesisEnclosureAssuranceAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
    {
        var ensureParenthesisEnclosure = commandContext.Chat.EnsureParenthesisEnclosure;
        ensureParenthesisEnclosure ^= true;
        commandContext.Chat.EnsureParenthesisEnclosure = ensureParenthesisEnclosure;

        var responseMarkdownV2 = ensureParenthesisEnclosure switch
        {
            true => @"✅ *Parenthesis Enclosure Assurance* is now _enabled_ in this chat\.",
            false => @"❌ *Parenthesis Enclosure Assurance* is now _disabled_ in this chat\.",
        };

        return commandContext.ReplyWithTextMessageAsync(responseMarkdownV2, parseMode: ParseMode.MarkdownV2, cancellationToken: cancellationToken);
    }
}
