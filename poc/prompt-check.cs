#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false
// Which rows does the model give a total to, and which lists, charts and cross tabs does it make? Prompts that differ from the examples in the system
// prompt. Run it after ANY change to that text: an unrelated line once moved 12 of 15 invoice
// totals to the orders. Costs API credit; needs the xaf-postgres container.
// Run from the repo root:  dotnet run poc/prompt-check.cs -- <runs per prompt> [model]
using System.Text.Json;
using DevExpress.DataAccess.ConnectionParameters;
using XafAIReportDesigner.Module.Services;

var service = new ReflectionSchemaDiscoveryService(typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly);
var system = ReportSpecTranslator.BuildSystemPrompt(service.GenerateDataSourceSchema() + "\n" + SchemaSqlDataSourceFactory.DescribeDataMembers(service.Schema));
var config = JsonDocument.Parse(File.ReadAllText("XafAIReportDesigner/XafAIReportDesigner.ReportDesigner/appsettings.Development.json")).RootElement;
string? Key(string provider) => config.TryGetProperty(provider, out var p) && p.TryGetProperty("ApiKey", out var k) ? k.GetString() : null;
var models = new AIModels(Key("Anthropic"), Key("OpenAI"), Key("Mistral"), args.Length > 1 ? args[1] : null, Key("Google"));
using var client = models.CreateChatClient(models.Default);
var parameters = new PostgreSqlConnectionParameters("localhost", 5432, "xafaireportdesigner", "xaf", "xaf123");
(string Prompt, string Owner)[] cases =
[
    ("Shippers, each on its own page, with the orders they carried and the items of those orders. Close each shipper with the total number of pieces.", "Shippers"),
    ("Employees with the orders they handled and the order items. Show the order date per order and the amount of every order.", "Orders"),
    ("Omzet per klant: per klant alle bestelregels met product, aantal en bedrag, en onderaan het totaalbedrag van de klant", "Customers"),
    ("Customers with their orders and the order lines; a subtotal after each order.", "Orders"),
    ("Categories with their products and how often each was ordered: list the order lines with quantity, and the total quantity per category.", "Categories"),
    ("Suppliers with products and the order lines of each product, total quantity per product", "Products"),
    // Charts (RPT-027). The prompts above must get none.
    ("One page per customer with company name and city, the orders with their items, and at the bottom a bar chart of the revenue per month.", "chart per Customers: OrderItems by month"),
    ("List of all products with name, category and unit price. At the end a pie chart of the number of products per category.", "one chart: Products Count by category"),
    ("Per medewerker een pagina met naam en de orders (datum, klant, vracht), met daaronder een lijngrafiek van de gemiddelde vrachtkosten per kwartaal. Aan het eind van het rapport een staafgrafiek van de omzet per land van de klant.", "line per Employees: Orders Avg by quarter; one bar: OrderItems Sum by country"),
    ("Customers with their orders. Add a chart comparing the revenue of 2023 and 2024 per month, and a scatter plot of freight against order amount.", "omitted: both charts"),
    // Cross tabs (RPT-028). The prompts above must get none.
    ("Kruistabel met de omzet per categorie (rijen) en maand (kolommen)", "one cross tab, nothing else: OrderItems Sum, category by month"),
    ("Pivot of revenue by category and product, with a column per quarter, only for orders shipped to Germany.", "one cross tab, nothing else: OrderItems Sum, category and product by quarter, filter on Orders.ShipCountry"),
    ("One page per customer with company name and city, the orders with their items, and under it a cross tab of the revenue per product category by month.", "cross tab per Customers: OrderItems Sum, category by month"),
    ("List of employees with their title. At the end a matrix of the number of orders: employees down the side, order status across the top.", "one cross tab: Orders Count, employee by status"),
    ("Cross tab of quantity and revenue side by side, per supplier by year.", "cross tab with one of the two, the other omitted"),
    // Several lists under each record (RPT-029). The prompts above must get none.
    ("One page per employee with name and title. Under it first the orders they handled (date, customer, freight) with the total freight, and below that a separate list of their territories with the region.", "2 lists per Employees: Orders with a freight total, EmployeeTerritories"),
    ("Per leverancier twee lijstjes onder elkaar: eerst de producten met prijs, daarna alle bestelregels van die producten met datum, aantal en bedrag, met onderaan het totaalbedrag.", "2 lists per Suppliers: Products, Products>OrderItems with a total per Suppliers"),
    ("Per product category: the products with price and stock, then below it the suppliers of those products, then a bar chart of the revenue per month.", "2 lists per Categories: Products twice, chart per Categories"),
    ("Customers with their orders; under every order its items, and under every order also a second list with the suppliers of those items.", "the list under every order omitted, or made per customer and said so"),
];
foreach (var (prompt, owner) in cases)
{
    var runs = await Task.WhenAll(Enumerable.Range(0, int.Parse(args[0])).Select(async _ =>
    {
        try
        {
            var refused = "";
            var r = await SpecPipeline.RollBestAsync(client, service.Schema, system, prompt, prompt, "X", parameters,
                status => { if (status.Contains("failed")) refused += " | " + status; });
            if (r.Report == null) return "NO REPORT";
            var s = JsonSerializer.Deserialize<ReportSpec>(r.SpecJson!)!;
            return $"{s.MasterView}>{string.Join(">", s.Levels.Select(l => l.Relation + (l.HeaderFields.Count > 0 ? "+" : "")))} per {string.Join(",", s.Totals.Select(t => t.Per).Distinct())} issues {r.Issues!.Count}"
                + string.Concat((s.Lists ?? []).Select(l => $"\n       list '{l.Title}': {string.Join(">", l.Levels.Select(x => x.Relation + (x.HeaderFields.Count > 0 ? "+" : "")))} ({string.Join(", ", l.Levels[^1].Columns.Select(c => c.Expression))}) totals {string.Join(", ", l.Totals.Select(t => $"{t.Expression} per {t.Per}"))}"))
                + string.Concat((s.Charts ?? []).Select(c => $"\n       {c.Type} per {c.Per ?? "-"}: {c.View} {c.Value} by {c.By} {c.Period}"))
                + string.Concat((s.CrossTabs ?? []).Select(c => $"\n       cross tab per {c.Per ?? "-"}: {c.View} {c.Value} rows {string.Join(" + ", c.Rows.Select(x => $"{x.By} {x.Period} '{x.Label}'"))} by {c.Column.By} {c.Column.Period} '{c.TotalLabel}' master fields {s.MasterFields.Count} filter {s.Filter}"))
                + string.Concat((s.Omitted ?? []).Select(o => "\n       omitted: " + o)) + refused;
        }
        catch (Exception ex) { return "EXCEPTION " + ex.Message[..Math.Min(160, ex.Message.Length)]; }
    }));
    Console.WriteLine($"\nexpected {owner}: {prompt}");
    foreach (var g in runs.GroupBy(x => x).OrderByDescending(g => g.Count())) Console.WriteLine($"  {g.Count()}x {g.Key}");
}
