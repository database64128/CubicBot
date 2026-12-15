using CubicBot.Telegram.Utils;
using Microsoft.EntityFrameworkCore;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram;

/// <summary>
/// Encapsulates message information.
/// </summary>
public class MessageContext
{
    private readonly MessageContext? _replyToMessageContext;
    private readonly Task _savedTask;

    /// <summary>
    /// Gets the bot client.
    /// </summary>
    public ITelegramBotClient BotClient { get; }

    /// <summary>
    /// Gets the message.
    /// </summary>
    public Message Message { get; }

    /// <summary>
    /// Gets the message's text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the user's ID.
    /// </summary>
    public long UserId { get; }

    /// <summary>
    /// Gets the user's personal stats object.
    /// </summary>
    public UserRecord Personal { get; }

    /// <summary>
    /// Gets the group's stats object.
    /// Null if the message was from a private chat.
    /// </summary>
    public GroupRecord? Group { get; }

    /// <summary>
    /// Gets the group member's stats object.
    /// Null if the message was from a private chat.
    /// </summary>
    public UserRecord? Member { get; }

    /// <summary>
    /// Gets the stats object of the current chat.
    /// </summary>
    public ChatCounters Chat { get; }

    /// <summary>
    /// Gets the user's stats object in the current chat.
    /// </summary>
    public UserRecord Actor { get; }

    /// <summary>
    /// Gets the <see cref="MessageContext"/> of the message replied by the current message.
    /// Null if the message was not a reply.
    /// </summary>
    public MessageContext? ReplyToMessageContext => _replyToMessageContext;

    private MessageContext(ITelegramBotClient botClient, Message message,
        UserRecord user, GroupRecord? group, UserRecord? member, MessageContext? reply, Task savedTask)
    {
        BotClient = botClient;
        Message = message;
        Text = ChatHelper.GetMessageText(message);
        UserId = ChatHelper.GetMessageSenderId(message);
        Personal = user;
        Group = group;
        Member = member;
        Chat = (ChatCounters?)group ?? user;
        Actor = member ?? user;
        _replyToMessageContext = reply;
        _savedTask = savedTask;
    }

    public static Task<MessageContext> CreateAsync(ITelegramBotClient botClient, Message message, BotDatabase database, CancellationToken cancellationToken = default) =>
        CreateAsync(botClient, message, database, Task.CompletedTask, cancellationToken);

    internal static async Task<MessageContext> CreateAsync(ITelegramBotClient botClient, Message message, BotDatabase database, Task savedTask, CancellationToken cancellationToken = default)
    {
        HashSet<long> userIds = [];
        HashSet<long> groupIds = [];
        for (var current = message; current is not null; current = current.ReplyToMessage)
        {
            userIds.Add(ChatHelper.GetMessageSenderId(current));
            if (current.Chat.Type is not ChatType.Private)
            {
                if (current.Chat.Id == 0)
                    throw new InvalidDataException("Group ID 0 is reserved for personal data.");
                groupIds.Add(current.Chat.Id);
            }
        }

        if (groupIds.Count > 0)
            await database.Groups.Where(x => groupIds.Contains(x.Id)).LoadAsync(cancellationToken);
        var scopes = groupIds.Append(0).ToArray();
        await database.Users.Include(x => x.Pronouns)
            .Where(x => scopes.Contains(x.GroupId) && userIds.Contains(x.UserId)).LoadAsync(cancellationToken);
        return Create(botClient, message, database, savedTask);
    }

    private static MessageContext Create(ITelegramBotClient botClient, Message message, BotDatabase database, Task savedTask)
    {
        var userId = ChatHelper.GetMessageSenderId(message);
        var user = GetUser(database, 0, userId);
        GroupRecord? group = null;
        UserRecord? member = null;
        if (message.Chat.Type is not ChatType.Private)
        {
            var groupId = message.Chat.Id;
            group = database.Groups.Local.FirstOrDefault(x => x.Id == groupId);
            if (group is null)
            {
                group = new GroupRecord { Id = groupId };
                database.Groups.Add(group);
            }
            member = GetUser(database, groupId, userId);
        }
        var reply = message.ReplyToMessage is null ? null : Create(botClient, message.ReplyToMessage, database, savedTask);
        return new MessageContext(botClient, message, user, group, member, reply, savedTask);
    }

    private static UserRecord GetUser(BotDatabase database, long groupId, long userId)
    {
        var user = database.Users.Local.FirstOrDefault(x => x.GroupId == groupId && x.UserId == userId);
        if (user is null)
        {
            user = new UserRecord { GroupId = groupId, UserId = userId };
            database.Users.Add(user);
        }
        return user;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="MessageContext"/> class
    /// from an existing <see cref="MessageContext"/> object.
    /// </summary>
    public MessageContext(MessageContext messageContext)
    {
        _replyToMessageContext = messageContext._replyToMessageContext;
        _savedTask = messageContext._savedTask;
        BotClient = messageContext.BotClient;
        Message = messageContext.Message;
        Text = messageContext.Text;
        UserId = messageContext.UserId;
        Personal = messageContext.Personal;
        Group = messageContext.Group;
        Member = messageContext.Member;
        Chat = messageContext.Chat;
        Actor = messageContext.Actor;
    }

    internal Task WaitForSaveAsync(CancellationToken cancellationToken = default) => _savedTask.WaitAsync(cancellationToken);
}
