using CubicBot.Telegram.Utils;
using System.Collections.Frozen;
using System.Runtime.InteropServices;

namespace CubicBot.Telegram.Stats;

public sealed class ParenthesisEnclosure : IStatsCollector
{
    private static readonly FrozenDictionary<char, char> s_enclosureDict = FrozenDictionary.ToFrozenDictionary(new Dictionary<char, char>
    {
        // bi-directional
        ['"'] = '"',

        // left -> right
        ['('] = ')',
        ['['] = ']',
        ['{'] = '}',
        ['<'] = '>',
        ['（'] = '）',
        ['【'] = '】',
        ['「'] = '」',
        ['《'] = '》',
        ['“'] = '”',

        // right -> left
        [')'] = '(',
        [']'] = '[',
        ['}'] = '{',
        ['>'] = '<',
        ['）'] = '（',
        ['】'] = '【',
        ['」'] = '「',
        ['》'] = '《',
        ['”'] = '“',
    });

    public static string GetCompensationString(ReadOnlySpan<char> msg)
    {
        List<char>? compensation = null;

        for (var i = 0; i < msg.Length; i++)
        {
            // Short-circuit 'x'.
            if (msg[i] == '\'' && i + 2 < msg.Length && msg[i + 2] == '\'')
            {
                i += 2;
                continue;
            }

            // Skip enclosed double quotes.
            if (msg[i] == '"' && i + 1 < msg.Length)
            {
                var nextDoubleQuote = msg[(i + 1)..].IndexOf('"');
                if (nextDoubleQuote != -1)
                {
                    i += 1 + nextDoubleQuote;
                    continue;
                }
            }

            // Handle enclosure signs.
            if (s_enclosureDict.TryGetValue(msg[i], out var otherHalf))
            {
                compensation ??= [];
                var lastThisHalfMatch = compensation.LastIndexOf(msg[i]);
                if (lastThisHalfMatch != -1)
                {
                    compensation.RemoveAt(lastThisHalfMatch);
                }
                else
                {
                    compensation.Add(otherHalf);
                }
            }
        }

        return compensation is { Count: > 0 }
            ? new string(CollectionsMarshal.AsSpan(compensation))
            : "";
    }

    public Task CollectAsync(MessageContext messageContext, CancellationToken cancellationToken = default)
    {
        var compensation = GetCompensationString(messageContext.Text);
        if (compensation.Length == 0)
            return Task.CompletedTask;

        messageContext.Actor.ParenthesesUnenclosed += compensation.Length;

        if (messageContext.Group is GroupRecord groupData)
        {
            groupData.ParenthesesUnenclosed += compensation.Length;
        }

        return messageContext.Chat.EnsureParenthesisEnclosure
            ? messageContext.ReplyWithTextMessageAsync(compensation, cancellationToken: cancellationToken)
            : Task.CompletedTask;
    }
}
