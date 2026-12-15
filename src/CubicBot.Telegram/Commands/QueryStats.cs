using CubicBot.Telegram.Utils;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using System.Text;
using Telegram.Bot;
using Telegram.Bot.Types.Enums;

namespace CubicBot.Telegram.Commands;

public sealed class QueryStats
{
    private readonly BotOptions _options;
    private readonly IDbContextFactory<BotDatabase> _dbFactory;

    public QueryStats(BotOptions options, IDbContextFactory<BotDatabase> dbFactory, List<CubicBotCommand> commands)
    {
        _options = options;
        _dbFactory = dbFactory;

        commands.Add(new("get_stats", "📅 View your stats in this chat, or reply to a message to view the sender's stats in this chat.", QueryUserStats));

        if (options.Stats.EnableCommandStats)
        {
            if (options.Commands.EnableCommon)
            {
                commands.Add(new("leaderboard_apologetic", "🙏 Who's the most apologetic person in this chat?", SendApologeticLeaderboardAsync));
                commands.Add(new("leaderboard_apologies_accepted", "😭 Who got the most apologies in this chat?", SendApologiesAcceptedLeaderboardAsync));
                commands.Add(new("leaderboard_chant", "📢 Who chants the most in this chat?", SendChantsLeaderboardAsync));
                commands.Add(new("leaderboard_drink", "🍺 Who drinks the most in this chat?", SendDrinkLeaderboardAsync));
                commands.Add(new("leaderboard_me", "🤳 Who loves themselves the most in this chat?", SendLoveThemselvesLeaderboardAsync));
                commands.Add(new("leaderboard_thankful", "😊 Who's the most thankful person in this chat?", SendThankfulLeaderboardAsync));
                commands.Add(new("leaderboard_appreciated", "💖 Who's the most appreciated person in this chat?", SendAppreciatedLeaderboardAsync));
            }

            if (options.Commands.EnableDice)
            {
                commands.Add(new("leaderboard_dice", "🎲 View dice rankings in this chat.", SendDicesLeaderboardAsync));
                commands.Add(new("leaderboard_dart", "🎯 View dart rankings in this chat.", SendDartsLeaderboardAsync));
                commands.Add(new("leaderboard_basketball", "🏀 View basketball rankings in this chat.", SendBasketballsLeaderboardAsync));
                commands.Add(new("leaderboard_soccer", "⚽ View soccer rankings in this chat.", SendSoccerGoalsLeaderboardAsync));
                commands.Add(new("leaderboard_roll", "🎰 View slot machine rankings in this chat.", SendSlotsRolledLeaderboardAsync));
                commands.Add(new("leaderboard_bowl", "🎳 View bowling rankings in this chat.", SendPinsKnockedLeaderboardAsync));
            }

            if (options.Commands.EnableConsentNotNeeded)
            {
                commands.Add(new("leaderboard_sexual", "💋 Who has the most sex in this chat?", SendSexualLeaderboardAsync));
            }

            if (options.Commands.EnableLawEnforcement)
            {
                commands.Add(new("leaderboard_criminal", "🦹 View criminal rankings in this chat.", SendCriminalLeaderboardAsync));
            }

            if (options.Commands.EnableChinese)
            {
                commands.Add(new("leaderboard_interrogations", "🔫 发起喝茶排行榜", SendInterrogationsInitiatedLeaderboardAsync));
                commands.Add(new("leaderboard_interrogated", "☕ 被请喝茶排行榜", SendInterrogatedLeaderboardAsync));
            }

            if (options.Commands.EnableSystemd)
            {
                commands.Add(new("leaderboard_systemd", "🐧 Who's the biggest systemd fan in this chat?", SendSystemdFandomLeaderboardAsync));
            }
        }

        if (options.Stats.EnableGrass)
        {
            commands.Add(new("leaderboard_grass", "🍀 View grass growth rankings in this chat.", SendGrassGrownLeaderboardAsync));
        }

        if (options.Stats.EnableCommandStats)
        {
            commands.Add(new("leaderboard_demanding", "👉 Who's the most demanding person in this chat?", SendDemandingLeaderboardAsync));
        }

        if (options.Stats.EnableMessageCounter)
        {
            commands.Add(new("leaderboard_talkative", "🗣️ Who's the most talkative person in this chat?", SendTalkativeLeaderboardAsync));
        }

        if (options.Stats.EnableTwoTripleThree)
        {
            commands.Add(new("leaderboard_2333", "🥈 2333 排行榜", SendTwoTripleThreeLeaderboardAsync));
        }

        if (options.Stats.EnableParenthesisEnclosure)
        {
            commands.Add(new("leaderboard_half_parentheses", "🌓 括号发一半排行榜", SendParenthesesUnenclosedLeaderboardAsync));
        }
    }

    public Task QueryUserStats(CommandContext commandContext, CancellationToken cancellationToken = default)
    {
        var targetPersonal = commandContext.ReplyToMessageContext?.Actor ?? commandContext.Actor;

        var responseSB = new StringBuilder();

        if (_options.Stats.EnableMessageCounter)
        {
            responseSB.AppendLine($"Messages processed: {targetPersonal.MessagesProcessed}");
        }

        if (_options.Stats.EnableCommandStats)
        {
            responseSB.AppendLine($"Commands handled: {targetPersonal.CommandsHandled}");
        }

        if (_options.Stats.EnableGrass)
        {
            responseSB.AppendLine($"生草数量: {targetPersonal.GrassGrown}");
        }

        if (_options.Stats.EnableTwoTripleThree)
        {
            responseSB.AppendLine($"2333 发送数量: {targetPersonal.TwoTripleThreesUsed}");
        }

        if (_options.Stats.EnableParenthesisEnclosure)
        {
            responseSB.AppendLine($"括号发一半数量: {targetPersonal.ParenthesesUnenclosed}");
        }

        #region 1. Common
        if (_options.Commands.EnableCommon)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("1. Common");
            responseSB.AppendLine($"Apologies sent: {targetPersonal.ApologiesSent}");
            responseSB.AppendLine($"Apologies received: {targetPersonal.ApologiesReceived}");
            responseSB.AppendLine($"Chants: {targetPersonal.ChantsUsed}");
            responseSB.AppendLine($"Drinks taken: {targetPersonal.DrinksTaken}");
            responseSB.AppendLine($"Times drank by others: {targetPersonal.DrankByOthers}");
            responseSB.AppendLine($"\"/me\" times: {targetPersonal.MesUsed}");
            responseSB.AppendLine($"Thank-yous sent: {targetPersonal.ThankYousSent}");
            responseSB.AppendLine($"Thank-yous received: {targetPersonal.ThankYousReceived}");
            responseSB.AppendLine($"Thanks said: {targetPersonal.ThanksSaid}");
            responseSB.AppendLine($"Vaccination shots administered: {targetPersonal.VaccinationShotsAdministered}");
            responseSB.AppendLine($"Vaccination shots received: {targetPersonal.VaccinationShotsReceived}");
        }
        #endregion

        #region 2. Dice
        if (_options.Commands.EnableDice)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("2. Dice");
            responseSB.AppendLine($"Dices thrown: {targetPersonal.DicesThrown}");
            responseSB.AppendLine($"Darts thrown: {targetPersonal.DartsThrown}");
            responseSB.AppendLine($"Basketballs thrown: {targetPersonal.BasketballsThrown}");
            responseSB.AppendLine($"Soccer Goals: {targetPersonal.SoccerGoals}");
            responseSB.AppendLine($"Slots rolled: {targetPersonal.SlotMachineRolled}");
            responseSB.AppendLine($"Pins knocked: {targetPersonal.PinsKnocked}");
        }
        #endregion

        #region 3. Consent Not Needed
        if (_options.Commands.EnableConsentNotNeeded)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("3. Consent Not Needed");
            responseSB.AppendLine($"Meals cooked: {targetPersonal.MealsCooked}");
            responseSB.AppendLine($"Cooked as meals: {targetPersonal.CookedByOthers}");
            responseSB.AppendLine($"Times throwing people: {targetPersonal.PersonsThrown}");
            responseSB.AppendLine($"Times being thrown: {targetPersonal.ThrownByOthers}");
            responseSB.AppendLine($"Times catching people: {targetPersonal.PersonsCaught}");
            responseSB.AppendLine($"Times being caught: {targetPersonal.CaughtByOthers}");
            responseSB.AppendLine($"Times using force: {targetPersonal.ForceUsed}");
            responseSB.AppendLine($"Times being forced: {targetPersonal.ForcedByOthers}");
            responseSB.AppendLine($"Times touching someone: {targetPersonal.TouchesGiven}");
            responseSB.AppendLine($"Times being touched: {targetPersonal.TouchesReceived}");
            responseSB.AppendLine($"Times initiating sex: {targetPersonal.SexInitiated}");
            responseSB.AppendLine($"Times accepting sex: {targetPersonal.SexReceived}");
        }
        #endregion

        #region 4. Not A Vegan
        if (_options.Commands.EnableNonVegan)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("4. Not A Vegan");
            responseSB.AppendLine($"Food eaten: {targetPersonal.FoodEaten}");
            responseSB.AppendLine($"Eaten as food: {targetPersonal.EatenByOthers}");
        }
        #endregion

        #region 5. Law Enforcement
        if (_options.Commands.EnableLawEnforcement)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("5. Law Enforcement");
            responseSB.AppendLine($"Cop calls: {targetPersonal.CopCallsMade}");
            responseSB.AppendLine($"Arrests made: {targetPersonal.ArrestsMade}");
            responseSB.AppendLine($"Arrests received: {targetPersonal.ArrestsReceived}");
            responseSB.AppendLine($"Verdicts given: {targetPersonal.VerdictsGiven}");
            responseSB.AppendLine($"Verdicts received: {targetPersonal.VerdictsReceived}");
            responseSB.AppendLine($"Overthrow attempts: {targetPersonal.OverthrowAttempts}");
            responseSB.AppendLine($"Overthrow attempts received: {targetPersonal.OverthrowAttemptsReceived}");
        }
        #endregion

        #region 6. Public Services
        if (_options.Commands.EnablePublicServices)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("6. Public Services");
            responseSB.AppendLine($"Ambulances called: {targetPersonal.AmbulancesCalled}");
            responseSB.AppendLine($"Fires reported: {targetPersonal.FiresReported}");
        }
        #endregion

        #region 7. Chinese
        if (_options.Commands.EnableChinese)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("7. 查水表");
            responseSB.AppendLine($"发起喝茶次数: {targetPersonal.InterrogationsInitiated}");
            responseSB.AppendLine($"被请喝茶次数: {targetPersonal.InterrogatedByOthers}");
        }
        #endregion

        #region 8. Chinese Tasks
        if (_options.Commands.EnableChineseTasks)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("8. 任务");
            responseSB.AppendLine($"OKs said: {targetPersonal.OkaysSaid}");
            responseSB.AppendLine($"OKs received: {targetPersonal.OkaysReceived}");
            responseSB.AppendLine($"Assignments created: {targetPersonal.AssignmentsCreated}");
            responseSB.AppendLine($"Assignments received: {targetPersonal.AssignmentsReceived}");
            responseSB.AppendLine($"Times unassigning: {targetPersonal.UnassignInitiated}");
            responseSB.AppendLine($"Times being unassigned: {targetPersonal.UnassignReceived}");
        }
        #endregion

        #region 9. Systemd
        if (_options.Commands.EnableSystemd)
        {
            responseSB.AppendLine();
            responseSB.AppendLine("9. Systemd");
            responseSB.AppendLine($"Systemctl commands used: {targetPersonal.SystemctlCommandsUsed}");
        }
        #endregion

        if (responseSB.Length == 0)
        {
            responseSB.Append("No stats.");
        }

        return commandContext.ReplyWithTextMessageAsync(responseSB.ToString(), cancellationToken: cancellationToken);
    }

    #region 1. Common
    public Task SendApologeticLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🙏 Who's the most apologetic person in this chat?",
                                null,
                                x => x.ApologiesSent,
                                cancellationToken);

    public Task SendApologiesAcceptedLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "😭 Apologies Accepted",
                                null,
                                x => x.ApologiesReceived,
                                cancellationToken);

    public Task SendChantsLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "📢 Who chants the most in this chat?",
                                null,
                                x => x.ChantsUsed,
                                cancellationToken);

    public Task SendDrinkLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🍺 Who drinks the most in this chat?",
                                null,
                                x => x.DrinksTaken,
                                cancellationToken);

    public Task SendLoveThemselvesLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🤳 Who loves themselves the most in this chat?",
                                null,
                                x => x.MesUsed,
                                cancellationToken);

    public Task SendThankfulLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "😊 Who's the most thankful person in this chat?",
                                null,
                                x => x.ThankYousSent,
                                cancellationToken);

    public Task SendAppreciatedLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "💖 Who's the most appreciated person in this chat?",
                                null,
                                x => x.ThankYousReceived,
                                cancellationToken);
    #endregion

    #region 2. Dice
    public Task SendDicesLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🎲 Dices Thrown",
                                x => x.DicesThrown,
                                x => x.DicesThrown,
                                cancellationToken);

    public Task SendDartsLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🎯 Darts Thrown",
                                x => x.DartsThrown,
                                x => x.DartsThrown,
                                cancellationToken);

    public Task SendBasketballsLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🏀 Basketballs Thrown",
                                x => x.BasketballsThrown,
                                x => x.BasketballsThrown,
                                cancellationToken);

    public Task SendSoccerGoalsLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "⚽ Soccer Goals",
                                x => x.SoccerGoals,
                                x => x.SoccerGoals,
                                cancellationToken);

    public Task SendSlotsRolledLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🎰 Slots Rolled",
                                x => x.SlotMachineRolled,
                                x => x.SlotMachineRolled,
                                cancellationToken);

    public Task SendPinsKnockedLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🎳 Pins Knocked",
                                x => x.PinsKnocked,
                                x => x.PinsKnocked,
                                cancellationToken);
    #endregion

    #region 3. Consent Not Needed
    public Task SendSexualLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "💋 Who's the most sexual person in this chat?",
                                x => x.SexInitiated,
                                x => x.SexInitiated,
                                cancellationToken);
    #endregion

    #region 5. Law Enforcement
    public Task SendCriminalLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🦹 Criminals",
                                x => x.ArrestsMade,
                                x => x.ArrestsReceived,
                                cancellationToken);
    #endregion

    #region 7. Chinese
    public Task SendInterrogationsInitiatedLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🔫 发起喝茶排行榜",
                                x => x.InterrogationsInitiated,
                                x => x.InterrogationsInitiated,
                                cancellationToken);

    public Task SendInterrogatedLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "☕ 被请喝茶排行榜",
                                x => x.InterrogatedByOthers,
                                x => x.InterrogatedByOthers,
                                cancellationToken);
    #endregion

    #region 9. Systemd
    public Task SendSystemdFandomLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🐧 Who's the biggest systemd fan in this chat?",
                                null,
                                x => x.SystemctlCommandsUsed,
                                cancellationToken);
    #endregion

    public Task SendGrassGrownLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🌿 生草排行榜",
                                x => x.GrassGrown,
                                x => x.GrassGrown,
                                cancellationToken);

    public Task SendDemandingLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "👉 Who's the most demanding person in this chat?",
                                x => x.CommandsHandled,
                                x => x.CommandsHandled,
                                cancellationToken);

    public Task SendTalkativeLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🗣️ Who's the most talkative person in this chat?",
                                x => x.MessagesProcessed,
                                x => x.MessagesProcessed,
                                cancellationToken);

    public Task SendTwoTripleThreeLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🥈 2333 排行榜",
                                x => x.TwoTripleThreesUsed,
                                x => x.TwoTripleThreesUsed,
                                cancellationToken);

    public Task SendParenthesesUnenclosedLeaderboardAsync(CommandContext commandContext, CancellationToken cancellationToken = default)
        => SendLeaderboardAsync(commandContext,
                                "🌓 括号发一半排行榜",
                                x => x.ParenthesesUnenclosed,
                                x => x.ParenthesesUnenclosed,
                                cancellationToken);

    private Task SendLeaderboardAsync(
        CommandContext commandContext,
        string? title,
        Expression<Func<GroupRecord, long>>? getTotal,
        Expression<Func<UserRecord, long>> getStats,
        CancellationToken cancellationToken = default)
    {
        var groupData = commandContext.Group;
        if (groupData is null)
        {
            return commandContext.ReplyWithTextMessageAsync("This command can only be used in group chats.", cancellationToken: cancellationToken);
        }

        return SendLeaderboardCoreAsync(commandContext, groupData.Id, title, getTotal, getStats, cancellationToken);
    }

    private async Task SendLeaderboardCoreAsync(
        CommandContext commandContext,
        long groupId,
        string? title,
        Expression<Func<GroupRecord, long>>? getTotal,
        Expression<Func<UserRecord, long>> getStats,
        CancellationToken cancellationToken)
    {
        var sendDummyReplyTask = commandContext.ReplyWithTextMessageAsync("Querying user information...", cancellationToken: cancellationToken);

        await commandContext.WaitForSaveAsync(cancellationToken);

        List<LeaderboardEntry> ranked;
        long? total = null;
        await using (var db = await _dbFactory.CreateDbContextAsync(cancellationToken))
        await using (await db.Database.BeginTransactionAsync(cancellationToken))
        {
            ranked = await db.GetLeaderboardAsync(groupId, getStats, cancellationToken);
            if (getTotal is not null)
            {
                total = await db.Groups
                    .AsNoTracking()
                    .Where(x => x.Id == groupId)
                    .Select(getTotal)
                    .SingleOrDefaultAsync(cancellationToken);
            }
        }

        var generateLeaderboardTasks = ranked.Select(async x => (await GetChatMemberFirstName(commandContext, x.UserId, cancellationToken), x.Value));
        (string firstName, long stats)[] leaderboard = await Task.WhenAll(generateLeaderboardTasks);

        var dummyReply = await sendDummyReplyTask;

        if (leaderboard.Length == 0 || leaderboard[0].stats <= 0L)
        {
            await commandContext.EditMessageTextWithRetryAsync(
                dummyReply.Id,
                "No stats.",
                cancellationToken: cancellationToken);

            return;
        }

        var replyBuilder = new StringBuilder();

        if (!string.IsNullOrEmpty(title))
        {
            replyBuilder.AppendLine($"*{ChatHelper.EscapeMarkdownV2Plaintext(title)}*");
        }

        if (total is not null)
        {
            replyBuilder.AppendLine($"Total: *{total.Value}*");
        }

        var maxNameLength = leaderboard.Max(x => x.firstName.Length);

        replyBuilder.AppendLine("```");

        for (var i = 0; i < leaderboard.Length; i++)
        {
            var barsCount = (int)((UInt128)(ulong)leaderboard[i].stats * 10 / (ulong)leaderboard[0].stats);
            string bars = new('█', barsCount);
            replyBuilder.AppendLine($"{i + 1,2}. {ChatHelper.EscapeMarkdownV2CodeBlock(leaderboard[i].firstName.PadRight(maxNameLength))} {leaderboard[i].stats,10} {bars}");
        }

        replyBuilder.AppendLine("```");

        await commandContext.EditMessageTextWithRetryAsync(
            dummyReply.Id,
            replyBuilder.ToString(),
            ParseMode.MarkdownV2,
            cancellationToken: cancellationToken);
    }

    private static async Task<string> GetChatMemberFirstName(CommandContext commandContext, long userId, CancellationToken cancellationToken = default)
    {
        string firstName;

        try
        {
            var chatMember = await commandContext.BotClient.GetChatMember(commandContext.Message.Chat.Id, userId, cancellationToken);
            firstName = chatMember.User.FirstName;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            firstName = "";
        }

        return firstName;
    }
}
