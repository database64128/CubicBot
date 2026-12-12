namespace CubicBot.Telegram.Legacy;

public sealed class GroupData : ChatData
{
    public Dictionary<long, UserData> Members { get; set; } = [];
}
