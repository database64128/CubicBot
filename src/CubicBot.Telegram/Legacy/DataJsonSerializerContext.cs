using System.Text.Json.Serialization;

namespace CubicBot.Telegram.Legacy;

[JsonSerializable(typeof(Data))]
[JsonSourceGenerationOptions(IgnoreReadOnlyProperties = true, GenerationMode = JsonSourceGenerationMode.Metadata)]
public partial class DataJsonSerializerContext : JsonSerializerContext
{
}
