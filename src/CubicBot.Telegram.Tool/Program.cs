using CubicBot.Telegram.Legacy;
using CubicBot.Telegram.Storage;
using System.CommandLine;
using System.Text;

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
        Console.WriteLine("Migration completed. The JSON file was not modified.");
        return 0;
    }
    catch (Exception ex) when (ex is not OperationCanceledException)
    {
        Console.Error.WriteLine($"Migration failed: {ex.Message}");
        return 1;
    }
});

var dataCommand = new Command("data", "Manage bot data.")
{
    migrateCommand,
};

var rootCommand = new RootCommand("A stupid and annoying chatbot for your group chats.")
{
    dataCommand,
};

Console.OutputEncoding = Encoding.UTF8;
return await rootCommand.Parse(args).InvokeAsync();
