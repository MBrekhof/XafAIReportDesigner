#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// DB-backed self-check for nested levels (RPT-018): every detail row in the database is printed,
// and totals cover the rows above them. Read-only; needs the dev PostgreSQL (docker start xaf-postgres).
// Run:  dotnet run poc/nesting-check.cs        (from the repo root)

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.XtraPrinting;
using Npgsql;
using XafAIReportDesigner.Module.Services;

var schema = new ReflectionSchemaDiscoveryService(
    typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly).Schema;
var parameters = new PostgreSqlConnectionParameters("localhost", 5432, "xafaireportdesigner", "xaf", "xaf123");
using var db = new NpgsqlConnection("Host=localhost;Port=5432;Database=xafaireportdesigner;Username=xaf;Password=xaf123");
db.Open();

// Customers have several orders: the case that printed 60 of 150 rows.
Check("Customers", "CustomersOrders",
    items: """SELECT count(*) FROM "Customers" c JOIN "Orders" o ON o."CustomerId" = c."ID" JOIN "OrderItems" i ON i."OrderId" = o."ID" """,
    middle: """SELECT count(*) FROM "Customers" c JOIN "Orders" o ON o."CustomerId" = c."ID" """,
    masters: """SELECT count(*) FROM "Customers" """);
// Some invoices have no orders: they keep their own page and print no blank order or item.
Check("Invoices", "InvoicesOrders",
    items: """SELECT count(*) FROM "Invoices" v JOIN "Orders" o ON o."InvoiceId" = v."ID" JOIN "OrderItems" i ON i."OrderId" = o."ID" """,
    middle: """SELECT count(*) FROM "Invoices" v JOIN "Orders" o ON o."InvoiceId" = v."ID" """,
    masters: """SELECT count(*) FROM "Invoices" """);

// No master fields and no header fields: both detail bands are empty, the page break must still work.
var bare = new ReportSpec("Bare", "Customers", PagePerMasterRow: true, [],
    [new LevelSpec("CustomersOrders", [], []),
     new LevelSpec("OrdersOrderItems", [], [new ColumnSpec("'ITEMROW'", "Item", null, false)])], []);
using (var bareReport = ReportSpecTranslator.BuildReport(bare, schema, "nesting-check", parameters))
{
    Equal(Scalar("""SELECT count(*) FROM "OrderItems" """), Count(Print(bareReport), "ITEMROW"), "no fields: every detail row printed");
    Equal(Scalar("""SELECT count(*) FROM "Customers" """), bareReport.Pages.Count, "no fields: one page per master row");
}

// RPT-023: totals per invoice over all its orders, however the model wrote the levels.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
const string Amount = "[Quantity] * [UnitPrice] * (1 - [Discount] / 100)";
const string FarAmount = "[OrdersOrderItems].[Quantity] * [OrdersOrderItems].[UnitPrice] * (1 - [OrdersOrderItems].[Discount] / 100)";
const string SqlAmount = """i."Quantity" * i."UnitPrice" * (1 - i."Discount" / 100)""";
const string FromItems = """FROM "Orders" o JOIN "OrderItems" i ON i."OrderId" = o."ID" WHERE o."InvoiceId" IS NOT NULL""";
var itemsPerInvoice = Scalar($"SELECT count(*) {FromItems}");
List<LevelSpec> twoLevels = [new("InvoicesOrders", [], []), new("OrdersOrderItems", [], [new ColumnSpec("'ITEMROW'", "HEADER", null, false)])];

foreach (var (name, levels, amount) in new (string, List<LevelSpec>, string)[]
{
    ("item fields through the order", [new("InvoicesOrders", [], [new ColumnSpec("'ITEMROW' + [OrdersOrderItems].[Quantity]", "HEADER", null, false)])], FarAmount),
    ("bare item fields on the order", [new("InvoicesOrders", [], [new ColumnSpec("'ITEMROW' + [Quantity]", "HEADER", null, false)])], Amount),
    ("table on the middle level", [new("InvoicesOrders", [], [new ColumnSpec("'ITEMROW' + [OrdersOrderItems].[Quantity]", "HEADER", null, false)]),
        new("OrdersOrderItems", [], [])], Amount),
    ("two levels", twoLevels, Amount),
})
{
    var text = Totals(levels, "Invoices", ("SUB", $"Sum({amount})"), ("VAT", $"Sum({amount}) * 0.21"));
    Equal(itemsPerInvoice, Count(text, "ITEMROW"), $"{name}: every item printed");
    Amounts($"SELECT sum({SqlAmount}) {FromItems} GROUP BY o.\"InvoiceId\"", text, "SUB", $"{name}: subtotal per invoice");
    Amounts($"SELECT sum({SqlAmount}) * 0.21 {FromItems} GROUP BY o.\"InvoiceId\"", text, "VAT", $"{name}: VAT per invoice");
    Equal(Scalar("""SELECT count(DISTINCT "InvoiceId") FROM "Orders" """), Count(text, "HEADER"), $"{name}: one table header per invoice");
}

var mixed = Totals(twoLevels, "Invoices", ("CNT", "Count()"), ("AVG", "Avg([Quantity])"), ("MAX", "Max([Quantity])"),
    ("FRT", "Sum([OrderItemsOrders].[Freight])"), ("MIX", "Sum([Quantity]) + Sum([OrderItemsOrders].[Freight])"));
Amounts($"""SELECT count(*) {FromItems} GROUP BY o."InvoiceId" """, mixed, "CNT", "count per invoice");
Amounts($"""SELECT avg(i."Quantity") {FromItems} GROUP BY o."InvoiceId" """, mixed, "AVG", "average per invoice, not an average of averages");
Amounts($"""SELECT max(i."Quantity") {FromItems} GROUP BY o."InvoiceId" """, mixed, "MAX", "maximum per invoice");
const string Freight = """SELECT sum("Freight") FROM "Orders" WHERE "InvoiceId" IS NOT NULL GROUP BY "InvoiceId" """;
Amounts(Freight, mixed, "FRT", "freight per invoice counts each order once");
Amounts($"""SELECT sum(i."Quantity") + (SELECT sum(f."Freight") FROM "Orders" f WHERE f."InvoiceId" = o."InvoiceId") {FromItems} GROUP BY o."InvoiceId" """,
    mixed, "MIX", "two aggregates over different rows in one total");

List<LevelSpec> threeLevels = [.. twoLevels.Select(l => l with { Columns = [] }), new("OrderItemsProducts", [], [new ColumnSpec("'ITEMROW'", "HEADER", null, false)])];
var three = Totals(threeLevels, "Invoices", ("SUM", "Sum([UnitPrice])"), ("AVG", "Avg([UnitPrice])"));
const string FromProducts = """FROM "Orders" o JOIN "OrderItems" i ON i."OrderId" = o."ID" JOIN "Products" p ON p."ID" = i."ProductId" WHERE o."InvoiceId" IS NOT NULL GROUP BY o."InvoiceId" """;
Equal(itemsPerInvoice, Count(three, "ITEMROW"), "three levels: every row printed");
Amounts($"""SELECT sum(p."UnitPrice") {FromProducts}""", three, "SUM", "three levels: sum per invoice");
Amounts($"""SELECT avg(p."UnitPrice") {FromProducts}""", three, "AVG", "three levels: average per invoice");

var perOrder = Totals([twoLevels[0] with { HeaderFields = [new FieldSpec("[OrderDate]", null, null)] }, twoLevels[1]], "InvoicesOrders", ("SUB", $"Sum({Amount})"), ("FRT", "Sum([OrderItemsOrders].[Freight])"));
Amounts($"SELECT sum({SqlAmount}) {FromItems} GROUP BY o.\"ID\"", perOrder, "SUB", "total per order");
Amounts("""SELECT "Freight" FROM "Orders" WHERE "InvoiceId" IS NOT NULL""", perOrder, "FRT", "an order's own freight is not multiplied by its items");

// RPT-017: a list prints every row once, its header on every page, and totals over all rows.
var orderList = new ReportSpec("List", "Orders", false, [new FieldSpec("'LISTROW'", "HEADER", null), new FieldSpec("[Freight]", "Freight", "n2")],
    [], [new TotalSpec("", "Sum([Freight])", "ALL{0:0.0000}"), new TotalSpec("", "Count()", "CNT{0:0.0000}")]);
using (var listReport = ReportSpecTranslator.BuildReport(orderList, schema, "nesting-check", parameters))
{
    var text = Print(listReport);
    Equal(Scalar("""SELECT count(*) FROM "Orders" """), Count(text, "LISTROW"), "list: every row printed once");
    // The text export joins the pages and keeps one header, so look at the pages themselves.
    Equal(listReport.Pages.Count, listReport.Pages.Cast<Page>().Count(page => HasText(page, "HEADER")), "list: a header on every page");
    Amounts("""SELECT sum("Freight") FROM "Orders" """, text, "ALL", "list: total over all rows");
    Amounts("""SELECT count(*) FROM "Orders" """, text, "CNT", "list: count over all rows");
    if (args.Length > 0) listReport.ExportToPdf(args[0]);
}

// RPT-022: the database applies the filter and the picked value, also after save and load.
const string SqlFilter = """WHERE o."Freight" >= 20 AND o."OrderDate" >= '2024-03-01' AND o."ShipCountry" = 'Germany'""";
var chosen = new ReportSpec("Picked", "Orders", true, [new FieldSpec("'MASTERROW'", null, null)],
    [new LevelSpec("OrdersOrderItems", [], [new ColumnSpec("'ITEMROW'", "Item", null, false), new ColumnSpec("[OrderItemsProducts].[Name]", "Product", null, false)])],
    [new TotalSpec("", "Sum([Quantity])", "SUM{0:0.0000}", "Orders")],
    "[Freight] >= 20 And [OrderDate] >= #2024-03-01#", new ParameterSpec("ShipCountry", "Country"));
using (var built = ReportSpecTranslator.BuildReport(chosen, schema, "nesting-check", parameters))
using (var layout = new MemoryStream())
using (var loaded = new DevExpress.XtraReports.UI.XtraReport())
{
    built.SaveLayoutToXml(layout);
    layout.Position = 0;
    loaded.LoadLayoutFromXml(layout);
    foreach (var report in new[] { built, loaded })
    {
        var name = report == built ? "picked" : "picked, after save and load";
        var sources = DevExpress.XtraReports.DataSourceManager.GetDataSources(report, includeSubReports: true).OfType<DevExpress.DataAccess.Sql.SqlDataSource>().Distinct().ToList();
        foreach (var source in sources) source.ConnectionParameters = parameters;
        report.RequestParameters = false;
        report.Parameters[0].Value = "Germany";
        var text = Print(report);
        Equal(Scalar($"""SELECT count(*) FROM "Orders" o {SqlFilter}"""), Count(text, "MASTERROW"), $"{name}: only the selected rows");
        Equal(Scalar($"""SELECT count(*) FROM "Orders" o JOIN "OrderItems" i ON i."OrderId" = o."ID" {SqlFilter}"""), Count(text, "ITEMROW"), $"{name}: only their details");
        Amounts($"""SELECT sum(i."Quantity") FROM "Orders" o JOIN "OrderItems" i ON i."OrderId" = o."ID" {SqlFilter} GROUP BY o."ID" """, text, "SUM", $"{name}: their totals");
        sources.Single().Fill("OrdersChoices"); // the report loads it only when it asks for the value
        Equal(Scalar("""SELECT count(DISTINCT "ShipCountry") FROM "Orders" WHERE "Freight" >= 20 AND "OrderDate" >= '2024-03-01'"""),
            sources.Single().Result["OrdersChoices"].Count(), $"{name}: every value once in the pick list");
    }
}
// What models also write: relative dates, enum numbers, functions, In and null tests.
foreach (var (filter, sql) in new[]
{
    ("[OrderDate] < AddDays(LocalDateTimeToday(), -30)", "\"OrderDate\" < current_date - 30"),
    ("[Status] = 2", "\"Status\" = 2"),
    ("[ShippedDate] Is Null Or [ShipCity] In ('Berlin', 'London')", "\"ShippedDate\" IS NULL OR \"ShipCity\" IN ('Berlin', 'London')"),
    ("Contains([ShipCity], 'on') And GetYear([OrderDate]) = 2024", "\"ShipCity\" LIKE '%on%' AND extract(year from \"OrderDate\") = 2024"),
    ("[OrderDate] Between(#2024-02-01#, #2024-06-30#)", "\"OrderDate\" BETWEEN '2024-02-01' AND '2024-06-30'"),
})
    using (var report = ReportSpecTranslator.BuildReport(orderList with { Filter = filter }, schema, "nesting-check", parameters))
        Equal(Scalar($"SELECT count(*) FROM \"Orders\" WHERE {sql}"), Count(Print(report), "LISTROW"), $"filter {filter}");

// RPT-029: several lists under each employee, below each other, each with its own rows and totals.
// The orders come twice: as a list of their own, and as the level above the items.
List<LevelSpec> itemLevels = [new("EmployeesOrders", [], []), new("OrdersOrderItems", [], [new ColumnSpec("'ITEMROW'", "Item", null, false), new ColumnSpec("[Quantity]", "Quantity", null, true)])];
var lists = new ReportSpec("Lists", "Employees", true, [new FieldSpec("'MASTERROW' + [LastName]", null, null)], [], [], Lists:
[
    new ListSpec("TITLEORDERS", [new("EmployeesOrders", [], [new ColumnSpec("'ORDERROW' + [ShipCity]", "Order", null, false)])],
        [new TotalSpec("", "Count()", "ORDERS{0:0.0000}", "Employees"), new TotalSpec("", "Sum([Freight])", "FREIGHT{0:0.0000}", "Employees")]),
    new ListSpec("TITLETERRITORIES", [new("EmployeesEmployeeTerritories", [], [new ColumnSpec("'AREAROW' + [EmployeeTerritoriesTerritories].[Name]", "Area", null, false)])],
        [new TotalSpec("", "Count()", "AREAS{0:0.0000}")]),
    new ListSpec("TITLEITEMS", itemLevels, [new TotalSpec("", $"Sum({Amount})", "AMOUNT{0:0.0000}", "Employees")]),
]);
using (var built = ReportSpecTranslator.BuildReport(lists, schema, "nesting-check", parameters))
using (var layout = new MemoryStream())
using (var loaded = new DevExpress.XtraReports.UI.XtraReport())
{
    var issues = SchemaSqlDataSourceFactory.ValidateBindings(built, schema);
    Equal(0, issues.Count, "lists: no issues " + string.Join("\n", issues));
    ReportSpecTranslator.AttachSpec(built, "{}", "p");
    built.SaveLayoutToXml(layout);
    layout.Position = 0;
    loaded.LoadLayoutFromXml(layout);
    Equal(0, ReportSpecTranslator.HasManualEdits(loaded) ? 1 : 0, "lists: save and load is not a manual edit");
    ((DevExpress.DataAccess.Sql.SqlDataSource)loaded.DataSource).ConnectionParameters = parameters;
    foreach (var bands in loaded.AllControls<DevExpress.XtraReports.UI.DetailReportBand>()) bands.DataSource = loaded.DataSource;
    foreach (var report in new[] { built, loaded })
    {
        var name = report == built ? "lists" : "lists, after save and load";
        var text = Print(report);
        // Per employee, so that a row under the wrong employee or in the wrong list counts as an error.
        var blocks = Regex.Split(text, "MASTERROW").Skip(1).ToList();
        Equal(Scalar("""SELECT count(*) FROM "Employees" """), blocks.Count, $"{name}: one block per employee");
        foreach (var block in blocks)
        {
            var employee = Regex.Match(block, @"^[^\r\n\t"",]+").Value.Trim();
            var where = $"""WHERE e."LastName" = '{employee.Replace("'", "''")}'""";
            var orders = Scalar($"""SELECT count(*) FROM "Employees" e JOIN "Orders" o ON o."EmployeeId" = e."ID" {where}""");
            var areas = Scalar($"""SELECT count(*) FROM "Employees" e JOIN "EmployeeTerritories" t ON t."EmployeeId" = e."ID" {where}""");
            var items = Scalar($"""SELECT count(*) FROM "Employees" e JOIN "Orders" o ON o."EmployeeId" = e."ID" JOIN "OrderItems" i ON i."OrderId" = o."ID" {where}""");
            Equal(orders, Count(block, "ORDERROW"), $"{name}: orders of {employee}");
            Equal(areas, Count(block, "AREAROW"), $"{name}: territories of {employee}");
            Equal(items, Count(block, "ITEMROW"), $"{name}: items of {employee}");
            // A list without rows prints nothing, its title included; the others print in the order of the spec.
            string[] expected = [.. Enumerable.Repeat("TITLEORDERS", orders > 0 ? 1 : 0), .. Enumerable.Repeat("ORDERROW", orders), .. Enumerable.Repeat("TITLETERRITORIES", areas > 0 ? 1 : 0),
                .. Enumerable.Repeat("AREAROW", areas), .. Enumerable.Repeat("TITLEITEMS", orders > 0 ? 1 : 0), .. Enumerable.Repeat("ITEMROW", items)];
            Equal(1, Regex.Matches(block, "TITLE[A-Z]+|[A-Z]+ROW").Select(m => m.Value).SequenceEqual(expected) ? 1 : 0, $"{name}: {employee}: each list whole, in order");
        }
        Amounts("""SELECT count(*) FROM "Orders" WHERE "EmployeeId" IS NOT NULL GROUP BY "EmployeeId" """, text, "ORDERS", $"{name}: number of orders per employee");
        Amounts("""SELECT sum("Freight") FROM "Orders" WHERE "EmployeeId" IS NOT NULL GROUP BY "EmployeeId" """, text, "FREIGHT", $"{name}: freight per employee");
        Amounts("""SELECT count(*) FROM "EmployeeTerritories" GROUP BY "EmployeeId" """, text, "AREAS", $"{name}: number of territories per employee");
        Amounts($"""SELECT sum({SqlAmount}) FROM "Orders" o JOIN "OrderItems" i ON i."OrderId" = o."ID" WHERE o."EmployeeId" IS NOT NULL GROUP BY o."EmployeeId" """, text, "AMOUNT", $"{name}: amount per employee");
    }
    if (args.Length > 1) built.ExportToPdf(args[1]);
}
// Without page breaks the lists start anywhere on a page: no title may stand alone at the bottom.
for (var blank = 0; blank < 12; blank++)
    using (var report = ReportSpecTranslator.BuildReport(lists with { PagePerMasterRow = false, MasterFields = [.. lists.MasterFields, .. Enumerable.Range(0, blank).Select(n => new FieldSpec($"'line {n}'", null, null))] }, schema, "nesting-check", parameters))
    {
        report.CreateDocument();
        var alone = report.Pages.Cast<Page>().Count(page =>
        {
            var texts = Texts(page).ToList();
            return new[] { ("TITLEORDERS", "ORDERROW"), ("TITLETERRITORIES", "AREAROW"), ("TITLEITEMS", "ITEMROW") }.Any(p => texts.LastIndexOf(p.Item1) > texts.FindLastIndex(t => t.StartsWith(p.Item2)));
        });
        Equal(0, alone, $"lists, {blank} extra lines: pages with a title and no row below it");
    }
// Some invoices have no orders: both lists stay away there, with their titles.
var invoiceLists = new ReportSpec("Lists", "Invoices", true, [new FieldSpec("'MASTERROW'", null, null)], [], [], Lists:
    [new ListSpec("TITLEORDERS", [new("InvoicesOrders", [], [new ColumnSpec("'ORDERROW'", "Order", null, false)])], []), new ListSpec("TITLEITEMS", twoLevels, [])]);
using (var report = ReportSpecTranslator.BuildReport(invoiceLists, schema, "nesting-check", parameters))
{
    var text = Print(report);
    var withOrders = Scalar("""SELECT count(DISTINCT "InvoiceId") FROM "Orders" """);
    Equal(Scalar("""SELECT count(*) FROM "Invoices" """), Count(text, "MASTERROW"), "invoice lists: every invoice printed");
    Equal(withOrders, Count(text, "TITLEORDERS"), "invoice lists: a title only where the list has rows");
    Equal(withOrders, Count(text, "TITLEITEMS"), "invoice lists: also for the second list");
    Equal(Scalar("""SELECT count(*) FROM "Orders" WHERE "InvoiceId" IS NOT NULL"""), Count(text, "ORDERROW"), "invoice lists: every order printed");
    Equal(itemsPerInvoice, Count(text, "ITEMROW"), "invoice lists: every item printed");
}
// A chart finds its way up through the list that has its view.
using (var report = ReportSpecTranslator.BuildReport(lists with { Charts = [new ChartSpec("bar", "Revenue", "Employees", "OrderItems", $"Sum({Amount})", "[OrderItemsProducts].[Name]", null, null)] }, schema, "nesting-check", parameters))
    Equal(0, SchemaSqlDataSourceFactory.ValidateBindings(report, schema).Count, "lists with a chart under them");

Console.WriteLine("nesting-check: all assertions passed");
return 0;

void Check(string master, string relation, string items, string middle, string masters)
{
    var spec = new ReportSpec("Check", master, PagePerMasterRow: true,
        [new FieldSpec("'MASTERROW'", null, null)],
        [new LevelSpec(relation, [new FieldSpec("'MIDDLEROW'", null, null)], []),
         new LevelSpec("OrdersOrderItems", [], [new ColumnSpec("'ITEMROW'", "Item", null, false)])],
        [new TotalSpec("Items", "Count()", "TOTAL{0}")]);
    using var report = ReportSpecTranslator.BuildReport(spec, schema, "nesting-check", parameters);
    var text = Print(report);

    int expectedItems = Scalar(items), expectedMasters = Scalar(masters);
    Equal(expectedMasters, Count(text, "MASTERROW"), $"{master}: one block per master row");
    Equal(Scalar(middle), Count(text, "MIDDLEROW"), $"{master}: every intermediate row printed");
    Equal(expectedItems, Count(text, "ITEMROW"), $"{master}: every detail row printed");
    Equal(expectedItems, Regex.Matches(text, @"TOTAL(\d+)").Sum(m => int.Parse(m.Groups[1].Value)), $"{master}: totals add up to every detail row");
    Equal(expectedMasters, report.Pages.Count, $"{master}: one page per master row");
}

string Totals(List<LevelSpec> levels, string per, params (string Tag, string Expression)[] totals)
{
    var spec = new ReportSpec("Totals", "Invoices", true, [new FieldSpec("[InvoiceNumber]", null, null)], levels,
        totals.Select(t => new TotalSpec("", t.Expression, t.Tag + "{0:0.0000}", per)).ToList());
    using var report = ReportSpecTranslator.BuildReport(spec, schema, "nesting-check", parameters);
    var issues = SchemaSqlDataSourceFactory.ValidateBindings(report, schema);
    if (issues.Count > 0) { Console.WriteLine("  FAIL issues: " + string.Join("\n", issues)); Environment.Exit(1); }
    return Print(report);
}

// The printed amounts are exactly those of the database: same number, same values.
void Amounts(string sql, string text, string tag, string what)
{
    using var command = new NpgsqlCommand(sql, db);
    using var reader = command.ExecuteReader();
    var expected = new List<decimal>();
    while (reader.Read()) expected.Add(Math.Round(Convert.ToDecimal(reader.GetValue(0)), 4, MidpointRounding.AwayFromZero));
    var printed = Regex.Matches(text, tag + @"(-?\d+\.\d+)").Select(m => decimal.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
    var wrong = expected.Order().Zip(printed.Order()).Count(p => Math.Abs(p.First - p.Second) > 0.0001m);
    if (expected.Count > 0 && expected.Count == printed.Count && wrong == 0) { Console.WriteLine($"  ok   {what} ({printed.Count})"); return; }
    Console.WriteLine($"  FAIL {what}: expected {expected.Count} amounts, printed {printed.Count}, {wrong} wrong\n{text[..Math.Min(1200, text.Length)]}");
    Environment.Exit(1);
}

static bool HasText(Page page, string text) => Texts(page).Contains(text);

// In the order they were printed.
static IEnumerable<string> Texts(Page page)
{
    var bricks = new DevExpress.XtraPrinting.Native.NestedBrickIterator(page.InnerBricks);
    while (bricks.MoveNext()) if (bricks.CurrentBrick is VisualBrick { Text: string text }) yield return text;
}

static string Print(DevExpress.XtraReports.UI.XtraReport report)
{
    report.CreateDocument();
    using var stream = new MemoryStream();
    report.ExportToText(stream, new TextExportOptions { Encoding = Encoding.UTF8 });
    return Encoding.UTF8.GetString(stream.ToArray());
}

int Scalar(string sql)
{
    using var command = new NpgsqlCommand(sql, db);
    return Convert.ToInt32(command.ExecuteScalar());
}

static int Count(string text, string marker) => Regex.Matches(text, marker).Count;

static void Equal(int expected, int actual, string what)
{
    if (expected == actual) { Console.WriteLine($"  ok   {what} ({actual})"); return; }
    Console.WriteLine($"  FAIL {what}: expected {expected}, got {actual}");
    Environment.Exit(1);
}
