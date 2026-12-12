namespace CubicBot.Telegram.Stats;

public sealed class MessageCounter : IStatsCollector
{
    public Task CollectAsync(MessageContext messageContext, CancellationToken _ = default)
    {
        messageContext.Actor.MessagesProcessed++;

        if (messageContext.Group is GroupRecord groupData)
            groupData.MessagesProcessed++;

        return Task.CompletedTask;
    }
}
