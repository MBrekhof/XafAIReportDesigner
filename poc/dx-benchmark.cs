#:package DevExpress.AIIntegration.Reporting.Common@26.2.3
#:package Microsoft.Extensions.AI.OpenAI@11.0.1
#:package Anthropic@13.23.0
#:package Npgsql@10.0.4
#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false
#:property NoWarn=$(NoWarn);OPENAI001

// RPT-020: DevExpress prompt-to-report against our own pipeline. Same prompt, schema, database,
// model, chat client and temperature. Costs OpenAI, Anthropic, Mistral or Google credit; needs the xaf-postgres container.
// A claude-* model needs Anthropic:ApiKey in the settings file below (poc/set-api-key.ps1 adds it),
// a mistral-* model Mistral:ApiKey (poc/set-api-key.ps1 Mistral), a gemini-* model Google:ApiKey (poc/set-api-key.ps1 Google);
// Mistral and Google run on the chat client of the apps.
// Run:  dotnet run poc/dx-benchmark.cs -- <model> <ours|dx> <invoice|customers> <runs> <output folder>
// Check the saved reports of a folder again, without a model:  dotnet run poc/dx-benchmark.cs -- recheck <folder>

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DevExpress.AIIntegration;
using DevExpress.AIIntegration.Reporting.Common.Extensions;
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Microsoft.Extensions.AI;
using Npgsql;
using XafAIReportDesigner.Module.Services;

var recheck = args is ["recheck", _];
if (recheck) args = ["", "", "", "0", args[1]];
if (args.Length != 5) { Console.WriteLine("args: <model> <ours|dx> <invoice|customers> <runs> <output folder>"); return 1; }
var (model, pipeline, scenario, runs, outDir) = (args[0], args[1], args[2], int.Parse(args[3]), args[4]);
Directory.CreateDirectory(outDir);
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");

const string InvoicePrompt =   // the prompt of poc/generate-poc.cs
    "Create an invoice report. One invoice per page. " +
    "Per invoice show invoice number, invoice date, due date, and the customer's company name, city and country. " +
    "Then a table with only that invoice's order items: product name, quantity, unit price, and line total with the discount applied. " +
    "At the bottom of each invoice: subtotal, 21% VAT, and grand total.";
const string CustomersPrompt =
    "Create a report of customers with their orders and order items. Start each customer on a new page. " +
    "Per customer show company name, city and country. Under it every order of that customer: order date and ship city, " +
    "followed by a table with that order's items: product name, quantity, unit price, and line total with the discount applied. " +
    "Below each order's items: the order total.";
Expected expected;
var prompt = scenario == "invoice" ? InvoicePrompt : CustomersPrompt;

var config = JsonDocument.Parse(File.ReadAllText(
    "XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/appsettings.Development.json"));
var providerName = model.StartsWith("claude-") ? "Anthropic"
    : model.StartsWith("mistral-") ? "Mistral"
    : model.StartsWith("gemini-") ? "Google"
    : "OpenAI";
var apiKey = recheck ? "" : config.RootElement.GetProperty(providerName).GetProperty("ApiKey").GetString()!;
var parameters = new PostgreSqlConnectionParameters("localhost", 5432, "xafaireportdesigner", "xaf", "xaf123");
var schemaService = new ReflectionSchemaDiscoveryService(
    typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly);
var schema = schemaService.Schema;
var schemaText = schemaService.GenerateDataSourceSchema() + "\n" + SchemaSqlDataSourceFactory.DescribeDataMembers(schema);

// What the RPT-004 recipe told DevExpress about bands; our translator needs no such text.
const string DxBandRules = """

Report band rules for the attached data source (follow these exactly):
- Set the report's DataMember to the master view name (e.g. "Invoices"); the root Detail band repeats once per master row.
- A DetailReportBand's DataMember must be an ABSOLUTE relation path that starts at the report's master view and uses RELATION NAMES, e.g. "Invoices.InvoicesOrders". Use one DetailReportBand per relation and nest them: "Invoices.InvoicesOrders.OrdersOrderItems" goes inside the "Invoices.InvoicesOrders" band.
- Scalar fields of the current row bind directly: [InvoiceNumber]. Never leave a label's expression empty ([]).
- Keep each master row's header, detail table and totals together; insert the page break after the master row's totals.
""";

if (recheck)
{
    foreach (var file in Directory.GetFiles(outDir, "*.repx").Order())
    {
        scenario = file.Contains("-invoice-") ? "invoice" : "customers";
        expected = LoadExpected();
        using var saved = new XtraReport();
        saved.LoadLayoutFromXml(file);
        foreach (var source in DevExpress.XtraReports.DataSourceManager.GetDataSources(saved, includeSubReports: true).OfType<DevExpress.DataAccess.Sql.SqlDataSource>())
            source.ConnectionParameters = parameters;
        string result;
        try { result = Check(saved); }
        catch (Exception ex) { result = "PRINT FAILED: " + Flatten(ex); }
        Console.WriteLine($"{Path.GetFileNameWithoutExtension(file)} | issues {SchemaSqlDataSourceFactory.ValidateBindings(saved, schema).Count} | {result}");
    }
    return 0;
}

expected = LoadExpected();
for (int run = 1; run <= runs; run++)
{
    // gpt-6 refuses tool calls, which DevExpress needs, on the Chat Completions API.
    // The Anthropic adapter drops the temperature below: Claude accepts none and always samples at 1.
    using var provider = model.StartsWith("claude-")
        ? new Anthropic.AnthropicClient { ApiKey = apiKey }.AsIChatClient(model, 32000)
        : model.StartsWith("mistral-")
            ? new AIModels(null, null, apiKey, model).CreateChatClient(model)
        : model.StartsWith("gemini-")
            ? new AIModels(null, null, null, model, apiKey).CreateChatClient(model)
        : model.StartsWith("gpt-6")
            ? new OpenAI.Responses.ResponsesClient(apiKey).AsIChatClient(model)
            : new OpenAI.Chat.ChatClient(model, apiKey).AsIChatClient();
    using var client = new MeteredClient(provider, model.StartsWith("claude-"));
    var name = $"{model}-{pipeline}-{scenario}-{run}";
    var watch = Stopwatch.StartNew();
    XtraReport? report = null;
    string status = "ok", printed = "";
    int issues = -1;
    double seconds;
    try
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(12));
        report = pipeline == "ours" ? await Ours(client) : await Dx(client, timeout.Token);
        seconds = watch.Elapsed.TotalSeconds;
        issues = SchemaSqlDataSourceFactory.ValidateBindings(report, schema).Count;
        report.SaveLayoutToXml(Path.Combine(outDir, name + ".repx"));
        printed = Check(report);
        report.ExportToPdf(Path.Combine(outDir, name + ".pdf"));
    }
    catch (Exception ex)
    {
        seconds = watch.Elapsed.TotalSeconds;
        status = (report == null ? "GENERATION FAILED: " : "PRINT FAILED: ") + Flatten(ex);
    }
    report?.Dispose();
    var line = $"{name} | {seconds:F1}s | calls {client.Calls} | in {client.Input} out {client.Output} | issues {issues} | {printed} | {status}";
    Console.WriteLine(line);
    File.AppendAllText(Path.Combine(outDir, "results.txt"), line + Environment.NewLine);
}
return 0;

async Task<XtraReport> Ours(IChatClient client)
{
    var result = await SpecPipeline.RollBestAsync(client, schema, ReportSpecTranslator.BuildSystemPrompt(schemaText),
        prompt, prompt, "XafAIReportDesigner", parameters);
    return result.Report ?? throw new InvalidOperationException("no valid spec after 3 rolls");
}

async Task<XtraReport> Dx(IChatClient client, CancellationToken cancel)
{
    var container = AIExtensionsContainerConsole.CreateDefaultAIExtensionContainer(client);
    container.RegisterReportingExtensions();
    var request = new PromptToReportRequest(prompt, schemaText + DxBandRules) { FixLayoutErrors = true };
    request.Options.Temperature = 1f;
    var report = await container.GeneratePromptToReportAsync(request, cancel);
    Attach(report);
    return report;
}

// The API returns layout and bindings without a data source (RPT-004). Assigning DataSource resets
// the bands' DataMember, so they are saved first; relative paths become absolute.
void Attach(XtraReport report)
{
    var member = report.DataMember;
    var saved = new List<(DetailReportBand Band, string Member)>();
    Collect(report.Bands, member);
    var source = SchemaSqlDataSourceFactory.Create(schema, "XafAIReportDesigner", parameters);
    report.DataSource = source;
    report.DataMember = member;
    foreach (var (band, path) in saved) { band.DataSource = source; band.DataMember = path; }

    void Collect(BandCollection bands, string parent)
    {
        foreach (var band in bands.OfType<DetailReportBand>())
        {
            var path = band.DataMember;
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(path) && path != parent && !path.StartsWith(parent + "."))
                path = parent + "." + path;
            saved.Add((band, path));
            Collect(band.Bands, path);
        }
    }
}

string Check(XtraReport report)
{
    report.CreateDocument();
    using var stream = new MemoryStream();
    report.ExportToText(stream, new TextExportOptions { Encoding = Encoding.UTF8 });
    var text = Encoding.UTF8.GetString(stream.ToArray());
    var numbers = Numbers(text);
    // A row counts when its product and its own line total are printed on one line. Largest first:
    // the total of one row can equal the unit price on another row of the same product.
    var lines = text.Split('\n').Select(l => (Text: l, Numbers: Numbers(l))).ToList();
    var items = expected.Lines.OrderByDescending(e => e.Amount).Count(e =>
    {
        var at = lines.FindIndex(l => l.Text.Contains(e.Product) && l.Numbers.Exists(n => Math.Abs(n - e.Amount) <= 0.011m));
        if (at >= 0) lines.RemoveAt(at);
        return at >= 0;
    });
    var masters = expected.Masters.Count(m => text.Contains(m));
    return $"pages {report.Pages.Count}, masters {masters}/{expected.Masters.Count}, item rows {items}/{expected.Lines.Count}, " +
        $"line totals {Found(expected.Lines.Select(l => l.Amount).ToList())}/{expected.Lines.Count}, totals {Found(expected.Totals)}/{expected.Totals.Count}";

    static List<decimal> Numbers(string s) => Regex.Matches(s, @"\d[\d,]*(\.\d+)?")
        .Select(m => decimal.Parse(m.Value.TrimEnd(','), NumberStyles.Number, CultureInfo.InvariantCulture)).ToList();

    // Every expected amount must be printed as often as it occurs; a cent of rounding is allowed.
    int Found(List<decimal> amounts)
    {
        var left = new List<decimal>(numbers);
        return amounts.Count(a =>
        {
            var at = left.FindIndex(n => Math.Abs(n - a) <= 0.011m);
            if (at >= 0) left.RemoveAt(at);
            return at >= 0;
        });
    }
}

Expected LoadExpected()
{
    const string Amount = """i."Quantity" * i."UnitPrice" * (1 - i."Discount" / 100)""";
    const string From = """FROM "OrderItems" i JOIN "Orders" o ON o."ID" = i."OrderId" JOIN "Products" p ON p."ID" = i."ProductId" """;
    if (scenario == "invoice")
    {
        var subtotals = Decimals($"""SELECT sum({Amount}) {From} WHERE o."InvoiceId" IS NOT NULL GROUP BY o."InvoiceId" """);
        return new(Strings("""SELECT "InvoiceNumber" FROM "Invoices" """),
            Rows($"""SELECT p."Name", {Amount} {From} WHERE o."InvoiceId" IS NOT NULL"""),
            [.. subtotals, .. subtotals.Select(s => s * 0.21m), .. subtotals.Select(s => s * 1.21m)]);
    }
    return new(Strings("""SELECT "CompanyName" FROM "Customers" """),
        Rows($"""SELECT p."Name", {Amount} {From}"""),
        Decimals($"""SELECT sum({Amount}) {From} GROUP BY o."ID" """));
}

List<string> Strings(string sql) => Query(sql, r => r.GetString(0));
List<(string Product, decimal Amount)> Rows(string sql) => Query(sql, r => (r.GetString(0), r.GetDecimal(1)));
List<decimal> Decimals(string sql) => Query(sql, r => r.GetDecimal(0));
List<T> Query<T>(string sql, Func<NpgsqlDataReader, T> read)
{
    using var db = new NpgsqlConnection("Host=localhost;Port=5432;Database=xafaireportdesigner;Username=xaf;Password=xaf123");
    db.Open();
    using var command = new NpgsqlCommand(sql, db);
    using var reader = command.ExecuteReader();
    var rows = new List<T>();
    while (reader.Read()) rows.Add(read(reader));
    return rows;
}

static string Flatten(Exception ex)
{
    var parts = new List<string>();
    for (var e = ex; e != null; e = e.InnerException) parts.Add($"{e.GetType().Name}: {e.Message}");
    return string.Join(" <- ", parts).ReplaceLineEndings(" ");
}

record Expected(List<string> Masters, List<(string Product, decimal Amount)> Lines, List<decimal> Totals);

// Counts calls and tokens, and sets the temperature both pipelines run at.
class MeteredClient(IChatClient inner, bool claude) : DelegatingChatClient(inner)
{
    public int Calls;
    public long Input, Output;

    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref Calls);
        var response = await base.GetResponseAsync(messages, WithTemperature(options), cancellationToken);
        Add(response.Usage);
        return response;
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref Calls);
        await foreach (var update in base.GetStreamingResponseAsync(messages, WithTemperature(options), cancellationToken))
        {
            foreach (var usage in update.Contents.OfType<UsageContent>()) Add(usage.Details);
            yield return update;
        }
    }

    ChatOptions WithTemperature(ChatOptions? options)
    {
        var copy = options?.Clone() ?? new ChatOptions();
        copy.Temperature = 1f;
        // DevExpress forces tool calls. Claude Opus 5.5 answers that with a 400, so it gets an instruction instead.
        if (claude && copy.ToolMode is RequiredChatToolMode required)
        {
            copy.ToolMode = ChatToolMode.Auto;
            copy.Instructions += $"\n\nYour next reply must be a call to {required.RequiredFunctionName ?? "one of the tools"}, not text.";
        }
        return copy;
    }

    void Add(UsageDetails? usage)
    {
        Interlocked.Add(ref Input, usage?.InputTokenCount ?? 0);
        Interlocked.Add(ref Output, usage?.OutputTokenCount ?? 0);
    }
}
