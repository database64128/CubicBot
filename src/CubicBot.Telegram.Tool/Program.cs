using CubicBot.Telegram.Tool;
using System.Text;

Console.OutputEncoding = Encoding.UTF8;
return await ToolCli.CreateRootCommand().Parse(args).InvokeAsync();
