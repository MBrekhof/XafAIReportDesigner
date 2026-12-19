#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// DB-backed self-check for charts (RPT-027): every bar, point and slice that is drawn has the value the
// database gives, also after save and load. Read-only; needs the dev PostgreSQL (docker start xaf-postgres).
// Run:  dotnet run poc/chart-check.cs [-- <folder for PDFs>]        (from the repo root)

using System.Globalization;
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.XtraCharts;
using DevExpress.XtraReports.UI;
using Npgsql;
using XafAIReportDesigner.Module.Services;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
var schema = new ReflectionSchemaDiscoveryService(
    typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly).Schema;
var parameters = new PostgreSqlConnectionParameters("localhost", 5432, "xafaireportdesigner", "xaf", "xaf123");
using var db = new NpgsqlConnection("Host=localhost;Port=5432;Database=xafaireportdesigner;Username=xaf;Password=xaf123");
db.Open();
var failed = 0;

const string Amount = "Sum([Quantity] * [UnitPrice] * (1 - [Discount] / 100))";
const string SqlAmount = """sum(i."Quantity" * i."UnitPrice" * (1 - i."Discount" / 100))""";
const string Items = """FROM "OrderItems" i JOIN "Orders" o ON i."OrderId" = o."ID" JOIN "Customers" c ON o."CustomerId" = c."ID" """;
List<LevelSpec> levels = [new("CustomersOrders", [new FieldSpec("[OrderDate]", "Date", "d")], []),
    new("OrdersOrderItems", [], [new ColumnSpec("[OrderItemsProducts].[Name]", "Product", null, false), new ColumnSpec("[Quantity]", "Quantity", null, true)])];
var customers = new ReportSpec("Customers", "Customers", true, [new FieldSpec("[CompanyName]", null, null)], levels,
    [new TotalSpec("Pieces", "Sum([Quantity])", "n0", "Customers")]);
var perMonth = new ChartSpec("bar", "Revenue per month", "Customers", "OrderItems", Amount, "[OrderItemsOrders].[OrderDate]", "month", "{0:n2}");
static string Period(string unit) => $"""to_char(date_trunc('{unit}', o."OrderDate"), 'YYYY-MM-DD')""";

Check("bar per month, per customer", customers, perMonth, $"""SELECT {Period("month")}, {SqlAmount} {Items} GROUP BY c."ID", 1""");
Check("bar per month, whole report", customers, perMonth with { Per = null }, $"""SELECT {Period("month")}, {SqlAmount} {Items} GROUP BY 1""");
Check("bar per quarter", customers, perMonth with { Per = null, Period = "quarter" }, $"""SELECT {Period("quarter")}, {SqlAmount} {Items} GROUP BY 1""");
Check("pie per year", customers, perMonth with { Per = null, Period = "year", Type = "pie" }, $"""SELECT {Period("year")}, {SqlAmount} {Items} GROUP BY 1""");
Check("pie per category, per customer", customers,
    new("pie", "Revenue per category", "Customers", "OrderItems", Amount, "[OrderItemsProducts].[ProductsCategories].[Name]", null, null),
    $"""SELECT coalesce(g."Name", '(none)'), {SqlAmount} {Items} LEFT JOIN "Products" p ON i."ProductId" = p."ID" LEFT JOIN "Categories" g ON p."CategoryId" = g."ID" GROUP BY c."ID", 1""");
Check("bar of orders per city", customers, new("bar", "Orders per city", null, "Orders", "Count()", "[ShipCity]", null, null),
    """SELECT coalesce(o."ShipCity", '(none)'), count(*)::numeric FROM "Orders" o JOIN "Customers" c ON o."CustomerId" = c."ID" GROUP BY 1""", top: 15);
Check("bar of revenue per product, the rest as Other", customers, perMonth with { Per = null, By = "[OrderItemsProducts].[Name]", Period = null },
    $"""SELECT coalesce(p."Name", '(none)'), {SqlAmount} {Items} LEFT JOIN "Products" p ON i."ProductId" = p."ID" GROUP BY 1""", top: 15);
Check("bar of average freight per status", customers, new("bar", "Average freight", null, "Orders", "Avg([Freight])", "[Status]", null, null),
    """SELECT CASE o."Status" WHEN 0 THEN 'New' WHEN 1 THEN 'Processing' WHEN 2 THEN 'Shipped' WHEN 3 THEN 'Delivered' ELSE 'Cancelled' END, avg(o."Freight") FROM "Orders" o JOIN "Customers" c ON o."CustomerId" = c."ID" GROUP BY 1""");
// A line shows the months without revenue as zero: without them it would suggest revenue there.
Check("line per month, per customer", customers, perMonth with { Type = "line" }, $"""
    WITH r AS (SELECT c."ID" id, date_trunc('month', o."OrderDate") m, {SqlAmount} v {Items} GROUP BY 1, 2),
    s AS (SELECT id, generate_series(min(m), max(m), interval '1 month') m FROM r GROUP BY id)
    SELECT to_char(s.m, 'YYYY-MM-DD'), coalesce(r.v, 0) FROM s LEFT JOIN r USING (id, m)
    """);
// A list: the chart sits under the table, below the totals, over the list's own rows.
var list = new ReportSpec("Orders", "Orders", false, [new FieldSpec("[OrderDate]", "Date", "d"), new FieldSpec("[Freight]", "Freight", "n2")], [],
    [new TotalSpec("Freight", "Sum([Freight])", "n2")]);
var freight = new ChartSpec("bar", "Freight per month", null, "Orders", "Sum([Freight])", "[OrderDate]", "month", null);
Check("list: freight per month", list, freight, $"""SELECT {Period("month")}, sum(o."Freight") FROM "Orders" o GROUP BY 1""");
Check("invoices: revenue per product", new ReportSpec("Invoices", "Invoices", true, [new FieldSpec("[InvoiceNumber]", null, null)], [], []),
    new("bar", "Per product", "Invoices", "OrderItems", Amount, "[OrderItemsProducts].[Name]", null, null),
    $"""SELECT p."Name", {SqlAmount} FROM "OrderItems" i JOIN "Orders" o ON i."OrderId" = o."ID" JOIN "Products" p ON i."ProductId" = p."ID" WHERE o."InvoiceId" IS NOT NULL GROUP BY o."InvoiceId", 1""", top: 15);
Check("orders per employee", customers, new("bar", "Employees", null, "Orders", "Count()", "[OrdersEmployees].[FirstName] + ' ' + [OrdersEmployees].[LastName]", null, null),
    """SELECT coalesce(e."FirstName" || ' ' || e."LastName", '(none)'), count(*)::numeric FROM "Orders" o LEFT JOIN "Employees" e ON o."EmployeeId" = e."ID" WHERE o."CustomerId" IS NOT NULL GROUP BY 1""", top: 15);
// Rows without the date are in no period and a missing related row shows as (none).
Check("orders shipped per month", customers, new("bar", "Shipped", null, "Orders", "Count()", "[ShippedDate]", "month", null),
    """SELECT to_char(date_trunc('month', "ShippedDate"), 'YYYY-MM-DD'), count(*)::numeric FROM "Orders" WHERE "CustomerId" IS NOT NULL AND "ShippedDate" IS NOT NULL GROUP BY 1""");
Check("orders per invoice status", customers, new("bar", "Invoices", null, "Orders", "Count()", "[OrdersInvoices].[Status]", null, null),
    """SELECT CASE v."Status" WHEN 0 THEN 'Draft' WHEN 1 THEN 'Sent' WHEN 2 THEN 'Paid' WHEN 3 THEN 'Overdue' WHEN 4 THEN 'Cancelled' ELSE '(none)' END, count(*)::numeric FROM "Orders" o LEFT JOIN "Invoices" v ON o."InvoiceId" = v."ID" WHERE o."CustomerId" IS NOT NULL GROUP BY 1""");
// The report's filter and the value picked at the start select the chart's rows too.
Check("filter and picked country", customers with { Filter = "Contains([CompanyName], 'a')", Parameter = new ParameterSpec("Country", "Country") }, perMonth with { Per = null },
    $"""SELECT {Period("month")}, {SqlAmount} {Items} WHERE c."CompanyName" LIKE '%a%' AND c."Country" = 'Germany' GROUP BY 1""");
Check("list with a filter", list with { Filter = "[Freight] >= 20" }, freight, $"""SELECT {Period("month")}, sum(o."Freight") FROM "Orders" o WHERE o."Freight" >= 20 GROUP BY 1""");

// What would draw a wrong or empty chart is refused, so that the model tries again.
Refused("freight counted per item", perMonth with { Value = "Sum([OrderItemsOrders].[Freight])" });
Refused("freight added to every item", perMonth with { Value = "Sum([Quantity] * [UnitPrice] + [OrderItemsOrders].[Freight])" });
Refused("a count of a field", perMonth with { Value = "Count([Quantity])" });
Refused("customers per customer", new("bar", "x", "Customers", "Customers", "Count()", "[Country]", null, null));
Refused("a date without a period", perMonth with { Period = null });
Refused("a period without a date", perMonth with { By = "[OrderItemsProducts].[Name]" });
Refused("two aggregates", perMonth with { Value = "Sum([Quantity]) / Count()" });
Refused("split by an id", perMonth with { By = "[OrderId]", Period = null });
Refused("a view above the master", perMonth with { View = "Categories", Value = "Count()", By = "[Name]", Period = null });
Refused("an unknown type", perMonth with { Type = "radar" });
Refused("a pie of averages", perMonth with { Type = "pie", Value = "Avg([Quantity])" });
Refused("per a level", perMonth with { Per = "Orders" });
Refused("through many rows", perMonth with { View = "Orders", Value = "Sum([OrdersOrderItems].[Quantity])", By = "[OrderDate]" });

Console.WriteLine(failed == 0 ? "chart-check: all assertions passed" : $"chart-check: {failed} FAILED");
return failed;

void Check(string what, ReportSpec spec, ChartSpec chart, string sql, int top = int.MaxValue)
{
    using var built = ReportSpecTranslator.BuildReport(spec with { Charts = [chart] }, schema, "chart-check", parameters);
    var issues = SchemaSqlDataSourceFactory.ValidateBindings(built, schema);
    if (issues.Count > 0) Fail($"{what}: {string.Join("; ", issues)}");
    ReportSpecTranslator.AttachSpec(built, "{}", "p");
    using var layout = new MemoryStream();
    built.SaveLayoutToXml(layout);
    layout.Position = 0;
    using var loaded = new XtraReport();
    loaded.LoadLayoutFromXml(layout);
    if (ReportSpecTranslator.HasManualEdits(loaded)) Fail($"{what}: reads as edited by hand after loading");
    if (chart == perMonth)
    {
        var options = loaded.AllControls<XRChart>().Single().Series[0].DateTimeSummaryOptions;
        options.MeasureUnit = DateTimeMeasureUnit.Year;
        if (!ReportSpecTranslator.HasManualEdits(loaded)) Fail($"{what}: a changed chart does not read as edited by hand");
        options.MeasureUnit = DateTimeMeasureUnit.Month;
    }

    var expected = Expected(sql, top);
    foreach (var report in new[] { built, loaded })
    {
        foreach (var source in DevExpress.XtraReports.DataSourceManager.GetDataSources(report, includeSubReports: true).OfType<DevExpress.DataAccess.Sql.SqlDataSource>().Distinct())
            source.ConnectionParameters = parameters;
        report.RequestParameters = false;
        if (report.Parameters.Count > 0) report.Parameters[0].Value = "Germany";
        var drawn = new List<(string, double)>();
        foreach (var control in report.AllControls<XRChart>())
            control.CustomDrawSeriesPoint += (_, e) => drawn.Add((
                e.SeriesPoint.ActualArgumentScaleType() == ScaleType.DateTime ? Start(e.SeriesPoint.DateTimeArgument, chart.Period!) : e.SeriesPoint.Argument,
                // The zero a line gets for a month without rows is drawn as 0 but reported as NaN.
                chart.Type == "line" && double.IsNaN(e.SeriesPoint.Values[0]) ? 0 : Math.Round(e.SeriesPoint.Values[0], 2)));
        report.CreateDocument();
        var missing = new List<(string, double)>(expected);
        var extra = drawn.Where(d => !missing.Remove(missing.FirstOrDefault(m => m.Item1 == d.Item1 && Math.Abs(m.Item2 - d.Item2) < 0.011))).ToList();
        var name = what + (report == loaded ? ", after save and load" : "");
        if (expected.Count > 0 && missing.Count == 0 && extra.Count == 0) Console.WriteLine($"  ok   {name} ({drawn.Count})");
        else Fail($"{name}: expected {expected.Count}, drawn {drawn.Count}, missing {string.Join(" ", missing.Take(4))}, extra {string.Join(" ", extra.Take(4))}");
        if (report == loaded && args.Length > 0) report.ExportToPdf(Path.Combine(args[0], what.Replace(':', ' ') + ".pdf"));
    }
}

List<(string, double)> Expected(string sql, int top)
{
    var rows = new List<(string, double)>();
    using var command = new NpgsqlCommand(sql, db);
    using var reader = command.ExecuteReader();
    while (reader.Read()) rows.Add((reader.GetString(0), Math.Round((double)reader.GetDecimal(1), 2)));
    if (rows.Count <= top || rows.Select(r => r.Item1).Distinct().Count() < rows.Count) return rows;
    rows = rows.OrderByDescending(r => r.Item2).ToList();
    return [.. rows.Take(top), ("Other", Math.Round(rows.Skip(top).Sum(r => r.Item2), 2))];
}

static string Start(DateTime date, string period) => new DateTime(date.Year,
    period == "year" ? 1 : period == "quarter" ? (date.Month - 1) / 3 * 3 + 1 : date.Month, 1).ToString("yyyy-MM-dd");

void Refused(string what, ChartSpec chart)
{
    try { ReportSpecTranslator.BuildReport(customers with { Charts = [chart] }, schema, "chart-check", parameters).Dispose(); }
    catch (InvalidOperationException ex) { Console.WriteLine($"  ok   refused: {what} ({ex.Message})"); return; }
    Fail($"not refused: {what}");
}

void Fail(string message) { failed++; Console.WriteLine("  FAIL " + message); }

static class Points
{
    // A date point has no text argument of its own.
    public static ScaleType ActualArgumentScaleType(this SeriesPoint point) =>
        point.DateTimeArgument > DateTime.MinValue ? ScaleType.DateTime : ScaleType.Qualitative;
}
