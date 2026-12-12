using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CubicBot.Telegram;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCubicBot(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<BotOptions>(configuration.GetSection(BotOptions.SectionName));
        var connectionString = configuration.GetConnectionString(BotDatabase.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
            connectionString = BotDatabase.DefaultConnectionString;
        services.AddPooledDbContextFactory<BotDatabase>(options => options.UseSqlite(connectionString));
        return services;
    }
}
