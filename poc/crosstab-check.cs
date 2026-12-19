#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// DB-backed self-check for cross tabs (RPT-028): every printed cell, total and subtotal stands under the right
// headers with the value the database gives, also after save and load. Read-only; needs the dev PostgreSQL
// (docker start xaf-postgres).
// Run:  dotnet run poc/crosstab-check.cs [-- <folder for PDFs>]        (from the repo root)

using System.Globalization;
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using Npgsql;
using XafAIReportDesigner.Module.Services;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
var schema = new ReflectionSchemaDiscoveryService(
    typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly).Schema;
var parameters = new PostgreSqlConnectionParameters("localhost", 5432, "xafaireportdesigner", "xaf", "xaf123");
using var db = new NpgsqlConnection("Host=localhost;Port=5432;Database=xafaireportdesigner;Username=xaf;Password=xaf123");
db.Open();
var failed = 0;

const string Amount = "Sum([Quantity] * [UnitPrice] * (1 - [Discount] / 100))";
const string SqlAmount = """i."Quantity" * i."UnitPrice" * (1 - i."Discount" / 100)""";
const string Items = """
    FROM "OrderItems" i JOIN "Orders" o ON i."OrderId" = o."ID" JOIN "Customers" c ON o."CustomerId" = c."ID"
    LEFT JOIN "Products" p ON i."ProductId" = p."ID" LEFT JOIN "Categories" g ON p."CategoryId" = g."ID"
    """;
const string Month = """to_char(o."OrderDate", 'Mon YYYY')""";
const string Category = """coalesce(g."Name", '(none)')""";
SplitSpec category = new("[OrderItemsProducts].[ProductsCategories].[Name]", null, "Category");
SplitSpec product = new("[OrderItemsProducts].[Name]", null, "Product");
SplitSpec month = new("[OrderItemsOrders].[OrderDate]", "month", null);
var perMonth = new CrossTabSpec("Revenue", null, "OrderItems", Amount, [category, product], month, "Total", "{0:n2}");
var alone = new ReportSpec("Revenue", "OrderItems", false, [], [], []);
List<LevelSpec> levels = [new("CustomersOrders", [new FieldSpec("[OrderDate]", "Date", "d")], []),
    new("OrdersOrderItems", [], [new ColumnSpec("[OrderItemsProducts].[Name]", "Product", null, false), new ColumnSpec("[Quantity]", "Quantity", null, true)])];
var customers = new ReportSpec("Customers", "Customers", true, [new FieldSpec("[CompanyName]", null, null)], levels,
    [new TotalSpec("Pieces", "Sum([Quantity])", "n0", "Customers")]);

// The base query gives owner, row 1, row 2 (null with one row field), column, value; the totals follow from it.
Check("category and product by month", alone, perMonth, "sum", $"""SELECT 1, {Category}, p."Name", {Month}, {SqlAmount} {Items}""", landscape: true);
Check("category by month", alone, perMonth with { Rows = [category] }, "sum", $"""SELECT 1, {Category}, null, {Month}, {SqlAmount} {Items}""", landscape: true);
Check("category by quarter", alone, perMonth with { Rows = [category], Column = month with { Period = "quarter" } }, "sum",
    $"""SELECT 1, {Category}, null, to_char(o."OrderDate", '"Q"Q YYYY'), {SqlAmount} {Items}""", landscape: false);
Check("category by year", alone, perMonth with { Column = month with { Period = "year" } }, "sum",
    $"""SELECT 1, {Category}, p."Name", to_char(o."OrderDate", 'YYYY'), {SqlAmount} {Items}""", landscape: false);
Check("per customer, under the items", customers, perMonth with { Per = "Customers" }, "sum",
    $"""SELECT dense_rank() over (order by c."ID"), {Category}, p."Name", {Month}, {SqlAmount} {Items}""", landscape: false);
Check("at the end, after customers", customers, perMonth with { Rows = [category] }, "sum",
    $"""SELECT 1, {Category}, null, {Month}, {SqlAmount} {Items}""", landscape: true);
// Periods down the side; an average of rows, not of averages.
Check("average quantity, month by category", alone, perMonth with { Value = "Avg([Quantity])", Rows = [month with { Label = "Month" }], Column = category }, "avg",
    $"""SELECT 1, {Month}, null, {Category}, i."Quantity"::numeric {Items}""", landscape: true);
Check("quarter and month by category", alone, perMonth with { Rows = [month with { Period = "quarter", Label = "Quarter" }, month with { Label = "Month" }], Column = category }, "sum",
    $"""SELECT 1, to_char(o."OrderDate", '"Q"Q YYYY'), {Month}, {Category}, {SqlAmount} {Items}""", landscape: true);
// Rows without a date or a related row stay in, so that the totals are complete. Enums show their names.
var orders = new ReportSpec("Orders", "Orders", false, [], [], []);
Check("orders by status and shipping month", orders, new("Orders", null, "Orders", "Count()", [new("[Status]", null, "Status")], new("[ShippedDate]", "month", null), "Totaal", null), "count",
    """SELECT 1, CASE o."Status" WHEN 0 THEN 'New' WHEN 1 THEN 'Processing' WHEN 2 THEN 'Shipped' WHEN 3 THEN 'Delivered' ELSE 'Cancelled' END, null, coalesce(to_char(o."ShippedDate", 'Mon YYYY'), '(none)'), 1::numeric FROM "Orders" o""", landscape: true);
Check("orders by shipping quarter, month and invoice status", orders, new("Orders", null, "Orders", "Count()",
    [new("[ShippedDate]", "quarter", "Quarter"), new("[ShippedDate]", "month", "Month")], new("[OrdersInvoices].[Status]", null, null), "Total", null), "count",
    """SELECT 1, coalesce(to_char(o."ShippedDate", '"Q"Q YYYY'), '(none)'), coalesce(to_char(o."ShippedDate", 'Mon YYYY'), '(none)'), CASE v."Status" WHEN 0 THEN 'Draft' WHEN 1 THEN 'Sent' WHEN 2 THEN 'Paid' WHEN 3 THEN 'Overdue' WHEN 4 THEN 'Cancelled' ELSE '(none)' END, 1::numeric FROM "Orders" o LEFT JOIN "Invoices" v ON o."InvoiceId" = v."ID" """, landscape: null);
Check("orders by invoice status and payment method by quarter", orders, new("Orders", null, "Orders", "Sum([Freight])",
    [new("[OrdersInvoices].[Status]", null, "Invoice"), new("[ShipCity]", null, "City")], new("[OrderDate]", "quarter", null), "Total", null), "sum",
    """SELECT 1, CASE v."Status" WHEN 0 THEN 'Draft' WHEN 1 THEN 'Sent' WHEN 2 THEN 'Paid' WHEN 3 THEN 'Overdue' WHEN 4 THEN 'Cancelled' ELSE '(none)' END, coalesce(o."ShipCity", '(none)'), to_char(o."OrderDate", '"Q"Q YYYY'), o."Freight" FROM "Orders" o LEFT JOIN "Invoices" v ON o."InvoiceId" = v."ID" """, landscape: false);
Check("orders by employee and status", orders, new("Orders", null, "Orders", "Count()", [new("[OrdersEmployees].[FirstName] + ' ' + [OrdersEmployees].[LastName]", null, "Employee")], new("[Status]", null, null), "Total", null), "count",
    """SELECT 1, coalesce(e."FirstName" || ' ' || e."LastName", '(none)'), null, CASE o."Status" WHEN 0 THEN 'New' WHEN 1 THEN 'Processing' WHEN 2 THEN 'Shipped' WHEN 3 THEN 'Delivered' ELSE 'Cancelled' END, 1::numeric FROM "Orders" o LEFT JOIN "Employees" e ON o."EmployeeId" = e."ID" """, landscape: false);
// No customer has an e-mail address: the rest of the name still shows.
Check("a name with a missing part", orders, new("Orders", null, "Orders", "Count()", [new("[OrdersCustomers].[Email] + '/' + [OrdersCustomers].[City]", null, "Customer")], new("[OrderDate]", "year", null), "Total", null), "count",
    """SELECT 1, coalesce(c."Email", '') || '/' || coalesce(c."City", ''), null, to_char(o."OrderDate", 'YYYY'), 1::numeric FROM "Orders" o JOIN "Customers" c ON o."CustomerId" = c."ID" """, landscape: false);
// A period above a field, and a field above a period.
Check("year and category by quarter", alone, perMonth with { Rows = [month with { Period = "year", Label = "Year" }, category], Column = month with { Period = "quarter" } }, "sum",
    $"""SELECT 1, to_char(o."OrderDate", 'YYYY'), {Category}, to_char(o."OrderDate", '"Q"Q YYYY'), {SqlAmount} {Items}""", landscape: false);
Check("category and quarter by year", alone, perMonth with { Rows = [category, month with { Period = "quarter", Label = "Quarter" }], Column = month with { Period = "year" } }, "sum",
    $"""SELECT 1, {Category}, to_char(o."OrderDate", '"Q"Q YYYY'), to_char(o."OrderDate", 'YYYY'), {SqlAmount} {Items}""", landscape: false);
// Under a list with a total in the same footer.
Check("under a list with a total", new ReportSpec("Orders", "Orders", false, [new FieldSpec("[OrderDate]", "Date", "d"), new FieldSpec("[Freight]", "Freight", "n2")], [], [new TotalSpec("Freight", "Sum([Freight])", "n2")]),
    perMonth with { Rows = [category], Column = month with { Period = "quarter" } }, "sum",
    $"""SELECT 1, {Category}, null, to_char(o."OrderDate", '"Q"Q YYYY'), {SqlAmount} {Items}""", landscape: false);
// Numbers across the top stand in number order, not 1, 10, 2.
Check("items by quantity", alone, perMonth with { Value = "Count()", Rows = [category], Column = new("[Quantity]", null, null), Format = null }, "count",
    $"""SELECT 1, {Category}, null, i."Quantity"::text, 1::numeric {Items}""", landscape: true);
// The report's filter and the value picked at the start select the rows too.
Check("filter and picked country", customers with { Filter = "Contains([CompanyName], 'a')", Parameter = new ParameterSpec("Country", "Country") }, perMonth with { Rows = [category] }, "sum",
    $"""SELECT 1, {Category}, null, {Month}, {SqlAmount} {Items} WHERE c."CompanyName" LIKE '%a%' AND c."Country" = 'Germany'""", landscape: true);
Check("per customer with a filter and a picked country", customers with { Filter = "Contains([CompanyName], 'a')", Parameter = new ParameterSpec("Country", "Country") }, perMonth with { Per = "Customers", Rows = [category] }, "sum",
    $"""SELECT dense_rank() over (order by c."ID"), {Category}, null, {Month}, {SqlAmount} {Items} WHERE c."CompanyName" LIKE '%a%' AND c."Country" = 'Germany'""", landscape: false);
// The filter counts for the width too: two months fit on a portrait page.
Check("filter on two months", orders with { Filter = "[OrderDate] < #2024-03-01#" }, perMonth with { Rows = [category] }, "sum",
    $"""SELECT 1, {Category}, null, {Month}, {SqlAmount} {Items} WHERE o."OrderDate" < '2024-03-01'""", landscape: false);

// A cross tab of a chart's report, and two in one report, do not print over each other.
using (var both = ReportSpecTranslator.BuildReport(customers with
       {
           Charts = [new ChartSpec("bar", "Revenue per month", null, "OrderItems", Amount, month.By, "month", null)],
           CrossTabs = [perMonth, perMonth with { Title = "Second", Rows = [category] }],
       }, schema, "crosstab-check", parameters))
{
    both.CreateDocument();
    var overlaps = 0;
    foreach (DevExpress.XtraPrinting.Page page in both.Pages)
    {
        var bricks = Texts(page);
        for (var a = 0; a < bricks.Count; a++)
            for (var b = a + 1; b < bricks.Count; b++)
            {
                if (bricks[a].Text == bricks[b].Text) continue; // a merged cell lies over its parts
                var common = System.Drawing.RectangleF.Intersect(bricks[a].Bounds, bricks[b].Bounds);
                if (common.Width > 3 && common.Height > 3) overlaps++;
            }
    }
    if (overlaps > 0 || both.AllControls<XRCrossTab>().Count() != 2) Fail($"two cross tabs and a chart: {overlaps} texts overlap"); else Console.WriteLine($"  ok   two cross tabs and a chart ({both.Pages.Count} pages)");
    if (args.Length > 0) both.ExportToPdf(Path.Combine(args[0], "two cross tabs and a chart.pdf"));
}

// A report of only a cross tab has no page per row.
using (var single = ReportSpecTranslator.BuildReport(alone with { PagePerMasterRow = true, CrossTabs = [perMonth with { Rows = [category] }] }, schema, "crosstab-check", parameters))
{
    single.CreateDocument();
    if (single.Pages.Count == 1) Console.WriteLine("  ok   only a cross tab: one page"); else Fail($"only a cross tab: {single.Pages.Count} pages");
}

Refused("three row fields", perMonth with { Rows = [category, product, category] });
Refused("freight counted per item", perMonth with { Value = "Sum([OrderItemsOrders].[Freight])" });
Refused("a date without a period", perMonth with { Column = month with { Period = null } });
Refused("split by an id", perMonth with { Rows = [new("[OrderId]", null, "Order")] });
Refused("numbers joined to a name", perMonth with { Rows = [new("[Quantity] + [UnitPrice]", null, "x")] });
Refused("only a constant", perMonth with { Rows = [new("'x'", null, "x")] });
Refused("per a level", perMonth with { Per = "Orders" });
Refused("through many rows", perMonth with { View = "Orders", Value = "Count()", Column = new("[OrdersOrderItems].[Quantity]", null, null) });
if (ReportSpecTranslator.ParseSpec("""{"masterView": "Orders", "crossTabs": [{"view": "Orders", "value": "Count()", "rows": [], "column": {"by": "[Status]"}}]}""") != null) Fail("a cross tab without rows parses");
if (ReportSpecTranslator.ParseSpec("""{"masterView": "Orders", "crossTabs": [{"view": "Orders", "value": "Count()", "rows": [{"by": "[ShipCity]"}]}]}""") != null) Fail("a cross tab without a column parses");

Console.WriteLine(failed == 0 ? "crosstab-check: all assertions passed" : $"crosstab-check: {failed} FAILED");
return failed;

void Check(string what, ReportSpec spec, CrossTabSpec crossTab, string aggregate, string sql, bool? landscape)
{
    using var built = ReportSpecTranslator.BuildReport(spec with { CrossTabs = [crossTab] }, schema, "crosstab-check", parameters);
    var issues = SchemaSqlDataSourceFactory.ValidateBindings(built, schema);
    if (issues.Count > 0) Fail($"{what}: {string.Join("; ", issues)}");
    if (landscape is bool expectedLandscape && built.Landscape != expectedLandscape) Fail($"{what}: landscape is {built.Landscape}");
    ReportSpecTranslator.AttachSpec(built, "{}", "p");
    using var layout = new MemoryStream();
    built.SaveLayoutToXml(layout);
    layout.Position = 0;
    using var loaded = new XtraReport();
    loaded.LoadLayoutFromXml(layout);
    if (ReportSpecTranslator.HasManualEdits(loaded)) Fail($"{what}: reads as edited by hand after loading");
    if (crossTab == perMonth)
    {
        var field = loaded.AllControls<XRCrossTab>().Single().DataFields[0];
        field.SummaryType = DevExpress.XtraReports.UI.CrossTab.SummaryType.Max;
        if (!ReportSpecTranslator.HasManualEdits(loaded)) Fail($"{what}: a changed cross tab does not read as edited by hand");
        field.SummaryType = DevExpress.XtraReports.UI.CrossTab.SummaryType.Sum;
    }

    var rows = crossTab.Rows.Count;
    var expected = Expected(sql, aggregate, rows, crossTab.TotalLabel!);
    // Known: the subtotal of the rows without a date is just "Total", right under its "(none)" row.
    if (crossTab.Rows[0].Period != null) expected = expected.Select(e => e with { Item1 = e.Item1 == "Total (none)" ? "Total " : e.Item1 }).ToList();
    foreach (var report in new[] { built, loaded })
    {
        foreach (var source in DevExpress.XtraReports.DataSourceManager.GetDataSources(report, includeSubReports: true).OfType<DevExpress.DataAccess.Sql.SqlDataSource>().Distinct())
            source.ConnectionParameters = parameters;
        report.RequestParameters = false;
        if (report.Parameters.Count > 0) report.Parameters[0].Value = "Germany";
        report.CreateDocument();
        var printed = Printed(report, crossTab, rows);
        var missing = new List<(string, string, double)>(expected);
        var extra = printed.Where(d => !missing.Remove(missing.FirstOrDefault(m => m.Item1 == d.Item1 && m.Item2 == d.Item2 && Math.Abs(m.Item3 - d.Item3) < 0.011))).ToList();
        var name = what + (report == loaded ? ", after save and load" : "");
        if (expected.Count > 0 && missing.Count == 0 && extra.Count == 0) Console.WriteLine($"  ok   {name} ({printed.Count} cells, {report.Pages.Count} pages)");
        else Fail($"{name}: expected {expected.Count}, printed {printed.Count}, missing {string.Join(" ", missing.Take(4))}, extra {string.Join(" ", extra.Take(4))}");
        if (report == loaded && args.Length > 0) report.ExportToPdf(Path.Combine(args[0], what + ".pdf"));
    }
}

// Reads the cells off the pages by their position: the row names on their left, the column name above them.
static List<(string Row, string Column, double Value)> Printed(XtraReport report, CrossTabSpec crossTab, int rows)
{
    var cells = new List<(string, string, double)>();
    var first = "";
    foreach (DevExpress.XtraPrinting.Page page in report.Pages)
    {
        List<(string Text, float Left)> header = [];
        foreach (var line in Texts(page).GroupBy(t => (int)Math.Round(t.Bounds.Top)).OrderBy(l => l.Key).Select(l => l.OrderBy(t => t.Bounds.Left).ToList()))
        {
            if (line[0].Text == crossTab.Rows[0].Label && (rows == 1 || line.Count > 1 && line[1].Text == crossTab.Rows[1].Label))
            {
                header = line.Select(t => (t.Text, t.Bounds.Left)).ToList();
                continue;
            }
            if (header.Count == 0) continue;
            var names = line.Where(t => t.Bounds.Left < header[rows].Left - 1).ToList();
            var total = names.Count > 0 && names[0].Text.StartsWith(crossTab.TotalLabel!); // a merged cell is there once per column it covers
            if (!total && names.Count > 0 && names[0].Bounds.Left < header[0].Left + 1 && names[0].Text != "") first = names[0].Text;
            var isTotal = names.Count > 0 && names[0].Text == crossTab.TotalLabel;
            var row = rows == 1 || total ? names.FirstOrDefault().Text : first + " / " + names[^1].Text;
            foreach (var value in line.Where(t => t.Bounds.Left >= header[rows].Left - 1 && t.Text != ""))
                cells.Add((row!, header.Last(h => h.Left <= value.Bounds.Left + 1).Text, double.Parse(value.Text, NumberStyles.Number)));
            if (isTotal) header = [];
        }
    }
    return cells;
}

static List<(string Text, System.Drawing.RectangleF Bounds)> Texts(DevExpress.XtraPrinting.Page page)
{
    var texts = new List<(string, System.Drawing.RectangleF)>();
    var bricks = new DevExpress.XtraPrinting.Native.NestedBrickIterator(page.InnerBricks);
    while (bricks.MoveNext())
        // What does not fit stays on the page's list, outside the paper.
        if (bricks.CurrentBrick is TextBrick { Text.Length: > 0 } brick && bricks.CurrentBrickRectangle.Left >= 0 && bricks.CurrentBrickRectangle.Right <= page.PageSize.Width - page.MarginsF.Right + 5) texts.Add((brick.Text, bricks.CurrentBrickRectangle));
    return texts;
}

List<(string, string, double)> Expected(string sql, string aggregate, int rows, string total)
{
    var sets = rows == 2 ? "(o, a, b, c), (o, a, b), (o, a, c), (o, a), (o, c), (o)" : "(o, a, c), (o, a), (o, c), (o)";
    var result = new List<(string, string, double)>();
    using var command = new NpgsqlCommand($"""
        SELECT grouping(a), {(rows == 2 ? "grouping(b)" : "0")}, grouping(c), a, {(rows == 2 ? "b" : "null::text")}, c, {aggregate}(v)::numeric
        FROM ({sql}) q(o, a, b, c, v) GROUP BY GROUPING SETS ({sets})
        """, db);
    using var reader = command.ExecuteReader();
    while (reader.Read())
    {
        var row = reader.GetInt32(0) == 1 ? total : rows == 1 ? reader.GetString(3)
            : reader.GetInt32(1) == 1 ? total + " " + reader.GetString(3) : reader.GetString(3) + " / " + reader.GetString(4);
        result.Add((row, reader.GetInt32(2) == 1 ? total : reader.GetString(5), (double)reader.GetDecimal(6)));
    }
    return result;
}

void Refused(string what, CrossTabSpec crossTab)
{
    try { ReportSpecTranslator.BuildReport(customers with { CrossTabs = [crossTab] }, schema, "crosstab-check", parameters).Dispose(); }
    catch (InvalidOperationException ex) { Console.WriteLine($"  ok   refused: {what} ({ex.Message})"); return; }
    Fail($"not refused: {what}");
}

void Fail(string message) { failed++; Console.WriteLine("  FAIL " + message); }
