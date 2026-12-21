#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// Quick connectivity probe through AIModels (Anthropic, OpenAI, Mistral, or Google).
// Run from the repo root:  dotnet run poc/tornado-probe.cs -- [model]
using System.Text.Json;
using Microsoft.Extensions.AI;
using XafAIReportDesigner.Module.Services;

var config = JsonDocument.Parse(File.ReadAllText(
    "XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/appsettings.Development.json")).RootElement;
string? Key(string provider) => config.TryGetProperty(provider, out var p) && p.TryGetProperty("ApiKey", out var k) ? k.GetString() : null;
var requested = args.Length > 0 ? args[0] : (config.TryGetProperty("AI", out var ai) && ai.TryGetProperty("GenerateModel", out var m) ? m.GetString() : null);
var models = new AIModels(Key("Anthropic"), Key("OpenAI"), Key("Mistral"), requested, Key("Google"));

using IChatClient client = models.CreateChatClient(models.Default);
var response = await client.GetResponseAsync("Reply with exactly: TORNADO-OK");
Console.WriteLine($"[{models.Default}] probe response: {response.Text}");
