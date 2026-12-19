#:package LlmTornado@*
#:package LlmTornado.Microsoft.Extensions.AI@*
#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false
// Which rows does the model give a total to? Prompts that differ from the examples in the system
// prompt. Run it after ANY change to that text: an unrelated line once moved 12 of 15 invoice
// totals to the orders. Costs OpenAI credit; needs the xaf-postgres container.
// Run from the repo root:  dotnet run poc/prompt-check.cs -- <runs per prompt> [model]
using System.Text.Json;
using DevExpress.DataAccess.ConnectionParameters;
using LlmTornado;
using LlmTornado.Code;
using LlmTornado.Microsoft.Extensions.AI;
using XafAIReportDesigner.Module.Services;

var service = new ReflectionSchemaDiscoveryService(typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly);
var system = ReportSpecTranslator.BuildSystemPrompt(service.GenerateDataSourceSchema() + "\n" + SchemaSqlDataSourceFactory.DescribeDataMembers(service.Schema));
var key = JsonDocument.Parse(File.ReadAllText("XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/appsettings.Development.json"))
    .RootElement.GetProperty("OpenAI").GetProperty("ApiKey").GetString()!;
var client = new TornadoApi([new ProviderAuthentication(LLmProviders.OpenAi, key)]).AsChatClient(args.Length > 1 ? args[1] : "gpt-6-luna");
var parameters = new PostgreSqlConnectionParameters("localhost", 5432, "xafaireportdesigner", "xaf", "xaf123");
(string Prompt, string Owner)[] cases =
[
    ("Shippers, each on its own page, with the orders they carried and the items of those orders. Close each shipper with the total number of pieces.", "Shippers"),
    ("Employees with the orders they handled and the order items. Show the order date per order and the amount of every order.", "Orders"),
    ("Omzet per klant: per klant alle bestelregels met product, aantal en bedrag, en onderaan het totaalbedrag van de klant", "Customers"),
    ("Customers with their orders and the order lines; a subtotal after each order.", "Orders"),
    ("Categories with their products and how often each was ordered: list the order lines with quantity, and the total quantity per category.", "Categories"),
    ("Suppliers with products and the order lines of each product, total quantity per product", "Products"),
];
foreach (var (prompt, owner) in cases)
{
    var runs = await Task.WhenAll(Enumerable.Range(0, int.Parse(args[0])).Select(async _ =>
    {
        try
        {
            var r = await SpecPipeline.RollBestAsync(client, service.Schema, system, prompt, prompt, "X", parameters);
            if (r.Report == null) return "NO REPORT";
            var s = JsonSerializer.Deserialize<ReportSpec>(r.SpecJson!)!;
            return $"{s.MasterView}>{string.Join(">", s.Levels.Select(l => l.Relation + (l.HeaderFields.Count > 0 ? "+" : "")))} per {string.Join(",", s.Totals.Select(t => t.Per).Distinct())} issues {r.Issues!.Count}";
        }
        catch (Exception ex) { return "EXCEPTION " + ex.Message[..Math.Min(160, ex.Message.Length)]; }
    }));
    Console.WriteLine($"\nexpected {owner}: {prompt}");
    foreach (var g in runs.GroupBy(x => x).OrderByDescending(g => g.Count())) Console.WriteLine($"  {g.Count()}x {g.Key}");
}
