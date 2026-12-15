using CubicBot.Telegram.Legacy;
using CubicBot.Telegram.Storage;
using CubicBot.Telegram.Utils;
using System.CommandLine;

namespace CubicBot.Telegram.Tool;

internal static class ToolCli
{
    public static RootCommand CreateRootCommand(TextWriter? output = null, TextWriter? error = null)
    {
        output ??= Console.Out;
        error ??= Console.Error;

        var jsonPathOption = new Option<string>("--json")
        {
            Description = "Legacy JSON file (default: data.json).",
            DefaultValueFactory = _ => "data.json",
        };
        var databasePathOption = new Option<string>("--database")
        {
            Description = $"Destination SQLite file (default: {BotDatabase.DefaultPath}).",
            DefaultValueFactory = _ => BotDatabase.DefaultPath,
        };
        var migrateCommand = new Command("migrate", "Import legacy JSON into a new SQLite database.")
        {
            jsonPathOption,
            databasePathOption,
        };
        migrateCommand.SetAction(async (result, cancellationToken) =>
        {
            try
            {
                await JsonMigration.MigrateAsync(result.GetValue(jsonPathOption)!, result.GetValue(databasePathOption)!, cancellationToken);
                output.WriteLine("Migration completed. The JSON file was not modified.");
                return 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                error.WriteLine($"Migration failed: {ex.Message}");
                return 1;
            }
        });

        var dataCommand = new Command("data", "Manage bot data.")
        {
            migrateCommand,
        };

        var lengthOption = new Option<int>("--length", "-l")
        {
            Description = $"Secret token length in characters ({WebhookSecretToken.MinLength}-{WebhookSecretToken.MaxLength}, default: {WebhookSecretToken.DefaultLength}).",
            DefaultValueFactory = _ => WebhookSecretToken.DefaultLength,
        };
        lengthOption.Validators.Add(result =>
        {
            var length = result.GetValue(lengthOption);
            if (length is < WebhookSecretToken.MinLength or > WebhookSecretToken.MaxLength)
                result.AddError($"Secret token length must be between {WebhookSecretToken.MinLength} and {WebhookSecretToken.MaxLength}.");
        });

        var generateSecretTokenCommand = new Command("generate-secret-token", "Generate a cryptographically secure webhook secret token.")
        {
            lengthOption,
        };
        generateSecretTokenCommand.SetAction(result =>
        {
            output.WriteLine(WebhookSecretToken.Generate(result.GetValue(lengthOption)));
            return 0;
        });

        var webhookCommand = new Command("webhook", "Manage webhook settings.")
        {
            generateSecretTokenCommand,
        };

        return new RootCommand("A stupid and annoying chatbot for your group chats.")
        {
            dataCommand,
            webhookCommand,
        };
    }
}
