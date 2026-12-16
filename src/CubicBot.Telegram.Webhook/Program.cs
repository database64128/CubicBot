using CubicBot.Telegram;
using CubicBot.Telegram.Webhook;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSystemd();
builder.Services.AddCubicBot(builder.Configuration);
builder.Services.Configure<WebhookOptions>(builder.Configuration.GetSection(WebhookOptions.SectionName));
builder.Services.ConfigureTelegramBot<JsonOptions>(opt => opt.SerializerOptions);
builder.Services.AddHttpClient();
builder.Services.AddSingleton<WebhookBotService>();
builder.Services.AddHostedService(p => p.GetRequiredService<WebhookBotService>());

var app = builder.Build();

var options = app.Services.GetRequiredService<IOptions<WebhookOptions>>().Value;
app.MapTelegramWebhook(options);

app.Run();
