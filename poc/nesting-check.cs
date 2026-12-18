#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// DB-backed self-check for nested levels (RPT-018): every detail row in the database is printed,
// and totals cover the rows above them. Read-only; needs the dev PostgreSQL (docker start xaf-postgres).
// Run:  dotnet run poc/nesting-check.cs        (from the repo root)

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
