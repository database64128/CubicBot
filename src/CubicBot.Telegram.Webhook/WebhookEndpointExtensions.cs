using CubicBot.Telegram.Utils;
using System.Text;
using System.Threading.Channels;
using Telegram.Bot.Types;

namespace CubicBot.Telegram.Webhook;

public static class WebhookEndpointExtensions
{
    private sealed class RequireWebhookSecretTokenMetadata;

    public static IEndpointConventionBuilder MapTelegramWebhook(this WebApplication app, WebhookOptions options) =>
        app.MapTelegramWebhook(
            options,
            static (Update update, WebhookBotService botService, CancellationToken cancellationToken) =>
                HandleUpdateAsync(update, botService.UpdateWriter, cancellationToken));

    internal static IEndpointConventionBuilder MapTelegramWebhook(
        this WebApplication app,
        WebhookOptions options,
        Delegate handler)
    {
        var secretToken = options.SecretToken;
        if (!string.IsNullOrEmpty(secretToken))
        {
            if (!WebhookSecretToken.IsValid(secretToken))
            {
                throw new InvalidOperationException(
                    $"Webhook secret token must be {WebhookSecretToken.MinLength} to {WebhookSecretToken.MaxLength} characters long and contain only A-Z, a-z, 0-9, '_', and '-'.");
            }

            var expectedTokenBytes = Encoding.UTF8.GetBytes(secretToken);
            app.UseRouting();
            app.Use((context, next) =>
            {
                if (context.GetEndpoint()?.Metadata.GetMetadata<RequireWebhookSecretTokenMetadata>() is not null &&
                    !HasValidSecretToken(context.Request.Headers, expectedTokenBytes))
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                }

                return next(context);
            });
        }

        return app.MapPost(options.RoutePattern, handler)
            .WithMetadata(new RequireWebhookSecretTokenMetadata());
    }

    private static bool HasValidSecretToken(IHeaderDictionary headers, ReadOnlySpan<byte> expectedTokenBytes) =>
        headers.TryGetValue(WebhookSecretToken.HeaderName, out var values) &&
        values.Count == 1 &&
        WebhookSecretToken.FixedTimeEquals(values[0], expectedTokenBytes);

    private static async Task<IResult> HandleUpdateAsync(Update update, ChannelWriter<Update> updateWriter, CancellationToken cancellationToken = default)
    {
        await updateWriter.WriteAsync(update, cancellationToken);
        return TypedResults.Ok();
    }
}
