using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;
using System.Reflection;

namespace CubicBot.Telegram.Storage;

public readonly record struct LeaderboardEntry(long UserId, long Value);

public static class LeaderboardQueries
{
    public static Task<List<LeaderboardEntry>> GetLeaderboardAsync(
        this BotDatabase database,
        long groupId,
        Expression<Func<UserRecord, long>> selector,
        CancellationToken cancellationToken = default)
    {
        if (selector.Body is not MemberExpression { Expression: ParameterExpression, Member: PropertyInfo property } ||
            property.PropertyType != typeof(long) ||
            database.Model.FindEntityType(typeof(UserRecord))?.FindProperty(property.Name) is not { } efProperty ||
            efProperty.IsPrimaryKey())
        {
            throw new ArgumentException("The leaderboard selector must name a mapped counter.", nameof(selector));
        }

        var name = property.Name;
        return database.Users
            .AsNoTracking()
            .Where(x => x.GroupId == groupId && EF.Property<long>(x, name) > 0)
            .OrderByDescending(x => EF.Property<long>(x, name))
            .ThenBy(x => x.UserId)
            .Select(x => new LeaderboardEntry(x.UserId, EF.Property<long>(x, name)))
            .Take(10)
            .ToListAsync(cancellationToken);
    }
}
