using CubicBot.Telegram;
using CubicBot.Telegram.LongPolling;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSystemd();
builder.Services.AddCubicBot(builder.Configuration);
builder.Services.AddHttpClient();
builder.Services.AddHostedService<LongPollingBotService>();

var host = builder.Build();
host.Run();
