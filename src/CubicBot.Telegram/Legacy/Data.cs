namespace CubicBot.Telegram.Legacy;

public sealed class Data
{
    /// <summary>
    /// Defines the default data version
    /// used by this version of the app.
    /// </summary>
    public const int DefaultVersion = 2;

    /// <summary>
    /// Gets or sets the data version number.
    /// </summary>
    public int Version { get; set; } = DefaultVersion;

    /// <summary>
    /// Gets or sets the dictionary that stores user stats.
    /// Key is user ID.
    /// Value is user stats object.
    /// </summary>
    public Dictionary<long, UserData> Users { get; set; } = [];

    /// <summary>
    /// Gets or sets the dictionary that stores group stats.
    /// Key is group ID.
    /// Value is group stats object.
    /// </summary>
    public Dictionary<long, GroupData> Groups { get; set; } = [];

    /// <summary>
    /// Updates data to the latest version.
    /// </summary>
    public void UpdateDataVersion()
    {
        switch (Version)
        {
            case 0:
                Version++;
                goto case 1;

            case 1:
                foreach (var (_, groupData) in Groups)
                {
                    foreach (var (_, userData) in groupData.Members)
                    {
                        groupData.InterrogatedByOthers += userData.InterrogatedByOthers;
                        groupData.GrassGrown += userData.GrassGrown;
                        groupData.ParenthesesUnenclosed += userData.ParenthesesUnenclosed;
                    }
                }

                Version++;
                goto case 2;

            case DefaultVersion:
                return;

            default:
                throw new NotSupportedException($"Data version {Version} is not supported.");
        }
    }
}
