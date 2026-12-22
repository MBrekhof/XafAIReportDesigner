#:package DevExpress.Reporting.Core@26.2.3
#:project ../XafAIReportDesigner/XafAIReportDesigner.Module/XafAIReportDesigner.Module.csproj
#:property PublishAot=false

// Offline self-check for ReportSpecTranslator (RPT-012). No LLM, no database: builds a
// report from a hand-written spec and asserts the produced expression bindings.
// Run:  dotnet run poc/translator-check.cs        (from the repo root)

using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.XtraReports.UI;
using XafAIReportDesigner.Module.Services;

var schemaService = new ReflectionSchemaDiscoveryService(
    typeof(XafAIReportDesigner.Module.Attributes.AIVisibleAttribute).Assembly);
var schema = schemaService.Schema;
var conn = new PostgreSqlConnectionParameters("localhost", 5432, "x", "x", "x");

// 1. Master-detail: apostrophe in a label, wrong-direction chain, format literal.
var spec = new ReportSpec("Check", "Invoices", PagePerMasterRow: true,
    MasterFields: [new FieldSpec("[InvoiceNumber]", "Customer's ref", null)],
    Levels: [new LevelSpec("InvoicesOrders", [new FieldSpec("[OrdersCustomers].[CompanyName]", "Customer", null)], []),
             new LevelSpec("OrdersOrderItems", [],
                 [new ColumnSpec("[ProductsOrderItems].[UnitPrice]", "List price", "n2", true),
                  new ColumnSpec("[OrdersOrderItems].[Quantity]", "Qty", null, true),
                  new ColumnSpec("[OrdersOrderItems].[OrderItemsProducts].[UnitPrice]", "List price 2", null, true)])],
    Totals: [new TotalSpec("Total", "Sum([Quantity] * [UnitPrice])", "c2")]);

var report = ReportSpecTranslator.BuildReport(spec, schema, "X", conn);
var expressions = AllExpressions(report).ToList();

Assert(expressions.Contains("'Customer''s ref: ' + [InvoiceNumber]"), "apostrophe in label is doubled", expressions);
Assert(expressions.Contains("FormatString('{0:n2}', [OrderItemsProducts.UnitPrice])"),
    "wrong-direction chain repaired to the PRODUCT price, not stripped to the line price", expressions);
Assert(expressions.Contains("[Quantity]"), "over-qualified chain still stripped", expressions);
Assert(expressions.Contains("[OrderItemsProducts.UnitPrice]"),
    "over-qualified chain keeps its explicit relation (not rewritten into a parent round trip)", expressions);
Assert(!expressions.Any(e => e.Contains("OrderItemsOrders")),
    "no hop-by-hop rewrite into a collection lookup", expressions);
Assert(expressions.Contains("'Customer: ' + [OrdersCustomers].[CompanyName]"),
    "intermediate headerFields bind from their own level", expressions);
Assert(SchemaSqlDataSourceFactory.ValidateBindings(report, schema).Count == 0, "no binding issues", expressions);
// RPT-018: one nested band per level, each with its absolute path and an explicit data source.
var outer = report.Bands.OfType<DetailReportBand>().Single();
var deep = outer.Bands.OfType<DetailReportBand>().Single();
Assert(outer.DataMember == "Invoices.InvoicesOrders" && deep.DataMember == "Invoices.InvoicesOrders.OrdersOrderItems",
    "levels are nested with absolute paths", [outer.DataMember, deep.DataMember]);
Assert(outer.DataSource == report.DataSource && deep.DataSource == report.DataSource, "explicit DataSource on every level", []);
Assert(!outer.ReportPrintOptions.PrintOnEmptyDataSource && !deep.ReportPrintOptions.PrintOnEmptyDataSource,
    "a level without rows prints nothing", []);
Assert(report.Bands.OfType<DetailBand>().Single().PageBreak == PageBreak.BeforeBandExceptFirstEntry,
    "page break on the master row", []);

// 2. Master-only report: PagePerMasterRow must land on the root Detail band.
var flat = new ReportSpec("Flat", "Customers", true, [new FieldSpec("[CompanyName]", null, null)], [], []);
var flatReport = ReportSpecTranslator.BuildReport(flat, schema, "X", conn);
Assert(flatReport.Bands.OfType<DetailBand>().Single().PageBreak == PageBreak.BeforeBandExceptFirstEntry,
    "page break on root Detail when there are no levels", []);

// 3. Format literal containing an apostrophe.
var fmt = new ReportSpec("Fmt", "Customers", false, [new FieldSpec("[CompanyName]", null, "{0}'s")], [], []);
var fmtExpr = AllExpressions(ReportSpecTranslator.BuildReport(fmt, schema, "X", conn)).Single();
Assert(fmtExpr == "FormatString('{0}''s', [CompanyName])", "apostrophe in format is doubled", [fmtExpr]);

// 4. RPT-013: ParseSpec shape guard and the validator's syntax gate.
Assert(ReportSpecTranslator.ParseSpec("{}") == null, "ParseSpec rejects {} (no masterView)", []);
Assert(ReportSpecTranslator.ParseSpec("not json") == null, "ParseSpec rejects non-JSON", []);
var partial = ReportSpecTranslator.ParseSpec("""{"masterView":"Customers"}""");
Assert(partial is { MasterFields.Count: 0, Levels.Count: 0, Totals.Count: 0 }, "ParseSpec fills missing collections", []);
var partialReport = ReportSpecTranslator.BuildReport(partial!, schema, "X", conn);
Assert(SchemaSqlDataSourceFactory.ValidateBindings(partialReport, schema).Count == 0, "partial spec still builds", []);
Assert(ReportSpecTranslator.ParseSpec("""{"masterView":"Customers","masterFields":[{"label":"Customer"}]}""") == null,
    "ParseSpec fails the roll on an entry without an expression (not silently dropped)", []);
var bare = new ReportSpec("Bare", "Customers", false, [new FieldSpec("Nope + 1", null, null)], [], []);
var bareIssues = SchemaSqlDataSourceFactory.ValidateBindings(ReportSpecTranslator.BuildReport(bare, schema, "X", conn), schema);
Assert(bareIssues.Any(i => i.Contains("'Nope' is not a column")), "unbracketed unknown field is caught via the parsed form", bareIssues);
var broken = new ReportSpec("Broken", "Customers", false, [new FieldSpec("[CompanyName] +", null, null)], [], []);
var brokenIssues = SchemaSqlDataSourceFactory.ValidateBindings(ReportSpecTranslator.BuildReport(broken, schema, "X", conn), schema);
Assert(brokenIssues.Any(i => i.Contains("does not parse")), "malformed expression is reported", brokenIssues);
var noMember = new XtraReport();
Assert(SchemaSqlDataSourceFactory.ValidateBindings(noMember, schema).Any(i => i.Contains("DataMember is empty")),
    "empty root DataMember is reported", []);

// 5. RPT-015: layout fingerprint survives a save/load round trip and notices a hand edit.
ReportSpecTranslator.AttachSpec(report, "{}", "p");
report.DisplayName = "renamed after attach"; // hosts do this; must not count as an edit
byte[] xml;
using (var ms = new MemoryStream()) { report.SaveLayoutToXml(ms); xml = ms.ToArray(); }
var reloaded = new XtraReport();
using (var ms = new MemoryStream(xml)) reloaded.LoadLayoutFromXml(ms);
Assert(!ReportSpecTranslator.HasManualEdits(reloaded), "no manual edits after save/load round trip", []);
// The web designer names unnamed controls on load ("label1"…) and saves them back — not an edit.
int n = 0;
foreach (var c in reloaded.AllControls<XRControl>()) if (string.IsNullOrEmpty(c.Name)) c.Name = "auto" + (++n);
Assert(n > 0 && !ReportSpecTranslator.HasManualEdits(reloaded), "designer-assigned control names are not an edit", []);
var deepBand = reloaded.Bands.OfType<DetailReportBand>().Single().Bands.OfType<DetailReportBand>().Single();
deepBand.FilterString = "[Quantity] > 1";
Assert(ReportSpecTranslator.HasManualEdits(reloaded), "detail band filter change is detected", []);
deepBand.FilterString = "";
Assert(!ReportSpecTranslator.HasManualEdits(reloaded), "reverting the filter clears the edit", []);
reloaded.Bands.OfType<DetailBand>().First().Controls.Add(new XRPictureBox { Name = "logo", WidthF = 50, HeightF = 50 });
Assert(ReportSpecTranslator.HasManualEdits(reloaded), "added control is detected as a manual edit", []);
Assert(!ReportSpecTranslator.HasManualEdits(flatReport), "report without fingerprint (pre-RPT-015) reports no edits", []);
// RPT-026: five fields per order make the order band taller than 100, and that height is not saved.
var tallSpec = ReportSpecTranslator.ParseSpec("""
    {"masterView":"Customers","levels":[
      {"relation":"CustomersOrders","headerFields":[{"expression":"[OrderDate]"},{"expression":"[ShippedDate]"},{"expression":"[ShipCity]"},{"expression":"[ShipCountry]"},{"expression":"[Freight]"}]},
      {"relation":"OrdersOrderItems","columns":[{"expression":"[Quantity]","header":"Quantity"}]}]}
    """)!;
var tallReport = ReportSpecTranslator.BuildReport(tallSpec, schema, "X", conn);
Assert(tallReport.Bands.OfType<DetailReportBand>().Single().HeightF > 100, "the test report has a tall order band", []);
ReportSpecTranslator.AttachSpec(tallReport, "{}", "p");
using (var ms = new MemoryStream())
{
    tallReport.SaveLayoutToXml(ms);
    ms.Position = 0;
    var again = new XtraReport();
    again.LoadLayoutFromXml(ms);
    Assert(!ReportSpecTranslator.HasManualEdits(again), "a tall detail report band is not an edit after save/load", []);
}

// 6. RPT-023: a column behind a one-to-many relation gets its own level; the validator reports what is left.
var oneLevel = new ReportSpec("One", "Invoices", true, [new FieldSpec("[InvoicesOrders].[OrdersCustomers].[CompanyName]", null, null)],
    [new LevelSpec("InvoicesOrders", [], [new ColumnSpec("[OrdersOrderItems].[Quantity]", "Qty", null, true), new ColumnSpec("[OrderDate]", "Date", null, false)])],
    [new TotalSpec("Items", "Sum([OrdersOrderItems].[Quantity])", null)]);
var oneReport = ReportSpecTranslator.BuildReport(oneLevel, schema, "X", conn);
var oneExpressions = AllExpressions(oneReport).ToList();
Assert(oneExpressions.Contains("[Quantity]") && oneExpressions.Contains("[OrderItemsOrders.OrderDate]"),
    "the table moves to the order items, the order's own column follows as a lookup", oneExpressions);
Assert(oneExpressions.Contains("Sum([OrdersOrderItems][].Sum([Quantity]))"), "the total stays per invoice", oneExpressions);
Assert(Issues(oneLevel).Count == 0, "no issue left, and a customer label through the orders is accepted", Issues(oneLevel));

ReportSpec Columns(string view, string relation, params string[] columns) =>
    new("C", view, false, [], [new LevelSpec(relation, [], columns.Select(c => new ColumnSpec(c, "c", null, false)).ToList())], []);
IReadOnlyList<string> Issues(ReportSpec s) => SchemaSqlDataSourceFactory.ValidateBindings(ReportSpecTranslator.BuildReport(s, schema, "X", conn), schema);

Assert(Issues(Columns("Suppliers", "SuppliersProducts", "[ProductsCategories].[CategoriesProducts].[Name]")).Any(i => i.Contains("first related row")),
    "a one-to-many step behind a lookup is reported", []);
Assert(Issues(Columns("Customers", "CustomersOrders", "[OrderDate]", "[OrdersOrderItems].Sum([Quantity] * [UnitPrice])")).Count == 0,
    "an aggregate over a related collection is left alone", Issues(Columns("Customers", "CustomersOrders", "[OrderDate]", "[OrdersOrderItems].Sum([Quantity] * [UnitPrice])")));
Assert(Issues(Columns("Customers", "CustomersOrders", "[OrdersOrderItems].Sum([Nope])")).Any(i => i.Contains("'Nope' is not a column")),
    "an unknown field inside a collection aggregate is reported", []);
Assert(Issues(Columns("Customers", "CustomersOrders", "[] + 1")).Any(i => i.Contains("empty operand")), "an empty operand is reported", []);
Assert(Issues(Columns("Customers", "CustomersOrders", "[OrdersOrderItems.OrderItemsProducts].Count()")).Any(i => i.Contains("first related row")),
    "an aggregate over a path that steps through a collection is reported", []);
var parentRow = new ReportSpec("P", "Invoices", false, [], [new LevelSpec("InvoicesOrders", [new FieldSpec("[^].[InvoiceNumber]", null, null)], []),
    new LevelSpec("OrdersOrderItems", [], [new ColumnSpec("[^.OrderDate]", "d", null, false), new ColumnSpec("[Quantity]", "q", null, true)])], []);
Assert(Issues(parentRow).Count == 0, "parent-row paths (^) give no false issue", Issues(parentRow));
try
{
    ReportSpecTranslator.BuildReport(oneLevel with { Totals = [new TotalSpec("T", "Count()", null, "Nope")] }, schema, "X", conn);
    Assert(false, "an unknown \"per\" fails the roll", []);
}
catch (InvalidOperationException ex) { Assert(ex.Message.Contains("'Nope'"), "an unknown \"per\" fails the roll", [ex.Message]); }
Assert(ReportSpecTranslator.ParseSpec("""{"masterView":"Invoices","totals":[{"expression":"Count()","per":"Invoices"}]}""")!.Totals[0].Per == "Invoices",
    "ParseSpec reads per", []);

// 7. RPT-017: a list without levels is one table, with its totals over the whole list.
var list = new ReportSpec("List", "Orders", false,
    [new FieldSpec("[OrdersCustomers].[CompanyName]", "Customer", null), new FieldSpec("[OrderDate]", null, "{0:d}"), new FieldSpec("[Freight]", "Freight", "n2")],
    [], [new TotalSpec("Total freight", "Sum([Freight])", null)]);
var listReport = ReportSpecTranslator.BuildReport(list, schema, "X", conn);
XRTableRow Row(Band band) => band.Controls.OfType<XRTable>().Single().Rows[0];
var listHeader = Row(listReport.Bands.OfType<GroupHeaderBand>().Single());
var listRow = Row(listReport.Bands.OfType<DetailBand>().Single());
Assert(listHeader.Cells.Cast<XRTableCell>().Select(c => c.Text).SequenceEqual(["Customer", "OrderDate", "Freight"]), "a list has a header row, with the field name where a label is missing",
    listHeader.Cells.Cast<XRTableCell>().Select(c => c.Text));
Assert(listRow.Cells.Count == 3 && listRow.Cells[1].TextAlignment == DevExpress.XtraPrinting.TextAlignment.MiddleLeft
    && listRow.Cells[2].TextAlignment == DevExpress.XtraPrinting.TextAlignment.MiddleRight, "a list row has one cell per field, numbers to the right", []);
Assert(listReport.Bands.OfType<ReportFooterBand>().Single().Controls.Count == 2, "the totals of a list are in the report footer", []);
Assert(Issues(list).Count == 0, "a list has no binding issues", Issues(list));
var paged = ReportSpecTranslator.BuildReport(list with { PagePerMasterRow = true }, schema, "X", conn);
Assert(paged.Bands.OfType<DetailBand>().Single().Controls.OfType<XRLabel>().Count() == 3, "one page per record keeps the stacked labels", []);

// 8. RPT-024: an id in a report is an issue, in a table and in a label; testing one is not.
Assert(Issues(Columns("Orders", "OrdersOrderItems", "[ProductId]", "[OrderItemsOrders].[ID]")).Count(i => i.Contains("raw id")) == 2, "raw ids in a table are reported", []);
Assert(Issues(new ReportSpec("L", "Orders", true, [new FieldSpec("[CustomerId]", "Customer", null)], [], [])).Count == 1, "a raw id in a label is reported", []);
Assert(Issues(Columns("Customers", "CustomersOrders", "[OrderDate]", "[OrdersOrderItems][[ProductId] Is Not Null].Count()")).Count == 0, "an id in the condition of an aggregate is not an issue",
    Issues(Columns("Customers", "CustomersOrders", "[OrderDate]", "[OrdersOrderItems][[ProductId] Is Not Null].Count()")));
foreach (var tested in new[] { "Iif([ProductId] Is Null, 'none', [OrderItemsProducts].[Name])", "Iif(IsNull([ProductId]), 'a', 'b')", "Iif([ProductId] = [OrderId], 'a', 'b')" })
    Assert(Issues(Columns("Orders", "OrdersOrderItems", "[Quantity]", tested)).Count == 0, $"testing an id is not an issue: {tested}", Issues(Columns("Orders", "OrdersOrderItems", "[Quantity]", tested)));
foreach (var shown in new[] { "Iif([Quantity] > 1, [ProductId], null)", "ToStr([ProductId])", "IsNull([ProductId], 'none')" })
    Assert(Issues(Columns("Orders", "OrdersOrderItems", "[Quantity]", shown)).Any(i => i.Contains("raw id")), $"a computed id is reported: {shown}", []);
Assert(Issues(Columns("Customers", "CustomersOrders", "[OrderDate]", "[OrdersOrderItems].Max([ProductId])")).Any(i => i.Contains("raw id")), "Max of an id is reported", []);

// 9. RPT-022: filter, parameter, omitted parts, and a data source with only the views in use.
var picked = new ReportSpec("P", "Orders", true, [new FieldSpec("[OrdersCustomers].[CompanyName]", null, null)],
    [new LevelSpec("OrdersOrderItems", [], [new ColumnSpec("[Quantity]", "q", null, true)])],
    [new TotalSpec("T", "Sum([Quantity])", null, "Orders")], "[ShipCity] <> 'x.[y]' And [Orders].[Freight] > 5", new ParameterSpec("[ShipCountry]", "Country"));
var pickedReport = ReportSpecTranslator.BuildReport(picked, schema, "X", conn);
var pickedSource = (DevExpress.DataAccess.Sql.SqlDataSource)pickedReport.DataSource;
Assert(pickedSource.Queries.Select(q => q.Name).Order().SequenceEqual(["Customers", "OrderItems", "Orders", "OrdersChoices"]), "only the views in use are queried",
    pickedSource.Queries.Select(q => q.Name));
Assert(pickedSource.Relations.All(r => r.MasterQueryName != "Products" && r.DetailQueryName != "Products"), "no relation to a view that is gone", []);
Assert(Issues(picked).Count == 0, "filter and parameter give no issue", Issues(picked));
var pickedFilter = SchemaSqlDataSourceFactory.MasterQuery(pickedReport).FilterString;
Assert(pickedFilter == "[Orders.ShipCity] <> 'x.[y]' And [Orders.Freight] > 5 And [Orders.ShipCountry] = ?pShipCountry", "the filter names the view's columns once", [pickedFilter]);
Assert(Issues(picked with { Filter = "[OrdersCustomers].[Country] = 'Germany'" }).Any(i => i.StartsWith("filter:")), "a filter on a related view is reported", []);
Assert(Issues(picked with { Filter = "[OrdersOrderItems].Count() > 1" }).Any(i => i.StartsWith("filter:")), "a filter with an aggregate is reported", []);
Fails(picked with { Filter = "[Freight] >" }, "does not parse");
Assert(Issues(picked with { Totals = [new TotalSpec("T", "Sum([Quantity])", null, "OrdersOrderItems")] }).Count == 0, "one level: a total per that level is per master row", []);
ReportSpec Per(string per) => new("P", "Customers", true, [], [new LevelSpec("CustomersOrders", [], []), new LevelSpec("OrdersOrderItems", [], [new ColumnSpec("[Quantity]", "q", null, true)])],
    [new TotalSpec("T", "Sum([Quantity])", null, per)]);
string Layout(ReportSpec s)
{
    using var ms = new MemoryStream();
    ReportSpecTranslator.BuildReport(s, schema, "X", conn).SaveLayoutToXml(ms);
    return System.Text.RegularExpressions.Regex.Replace(System.Text.Encoding.UTF8.GetString(ms.ToArray()), "Base64=\"[^\"]*\"", "");
}
Assert(Layout(Per("Orders")) == Layout(Per("CustomersOrders")) && Layout(Per("Orders")) != Layout(Per("Customers")), "a total per view name is a total per the relation that lists it", []);
Assert(Issues(Per("CustomersOrders")).Any(i => i.Contains("totals per CustomersOrders")), "a total per a row that prints nothing is reported", Issues(Per("CustomersOrders")));
Assert(Issues(Per("Customers")).Count == 0, "a total per master row over a level that prints nothing is fine", Issues(Per("Customers")));
Assert(Issues(Per("CustomersOrders") with { Levels = [new LevelSpec("CustomersOrders", [new FieldSpec("[OrderDate]", "d", null)], []), Per("").Levels[1]] }).Count == 0,
    "a total per a row that prints its date is fine", []);
Fails(Per("OrdersOrderItems"), "\"per\"");
Fails(Per("OrderItems"), "\"per\"");
Fails(picked with { Parameter = new ParameterSpec("Nope", null) }, "'Nope'");
Assert(((DevExpress.DataAccess.Sql.SqlDataSource)ReportSpecTranslator.BuildReport(parentRow, schema, "X", conn).DataSource).Queries.Count == schema.Entities.Count,
    "a parent-row path keeps every view", []);

ReportSpecTranslator.AttachSpec(pickedReport, "{}", "p");
using (var ms = new MemoryStream())
{
    pickedReport.SaveLayoutToXml(ms);
    ms.Position = 0;
    var again = new XtraReport();
    again.LoadLayoutFromXml(ms);
    Assert(!ReportSpecTranslator.HasManualEdits(again), "filter and parameter survive a save/load round trip", []);
    SchemaSqlDataSourceFactory.MasterQuery(again).FilterString = "[Orders.Freight] > 6";
    Assert(ReportSpecTranslator.HasManualEdits(again), "a changed query filter is a manual edit", []);
}
foreach (var column in new[] { "OrderDate", "Freight", "Status", "ShipCity" })
{
    ParameterEdit(column, "nothing", false, p => { });
    ParameterEdit(column, "margin bands of the web designer", false, p => { p.Report.Bands.Add(new TopMarginBand()); p.Report.Bands.Add(new BottomMarginBand()); });
    ParameterEdit(column, "a label in the margin", true, p => { p.Report.Bands.Add(new TopMarginBand()); p.Report.Bands[BandKind.TopMargin].Controls.Add(new XRLabel { Text = "x" }); });
    ParameterEdit(column, "its type", true, p => p.P.Type = typeof(Guid));
    ParameterEdit(column, "its value list", true, p => ((DevExpress.XtraReports.Parameters.DynamicListLookUpSettings)p.P.ValueSourceSettings).ValueMember = "Other");
    ParameterEdit(column, "no value list", true, p => p.P.ValueSourceSettings = null);
    ParameterEdit(column, "hidden", true, p => p.P.Visible = false);
}
void ParameterEdit(string column, string what, bool edited, Action<(DevExpress.XtraReports.Parameters.Parameter P, XtraReport Report)> edit)
{
    var report = ReportSpecTranslator.BuildReport(picked with { Parameter = new ParameterSpec(column, null) }, schema, "X", conn);
    ReportSpecTranslator.AttachSpec(report, "{}", "p");
    using var saved = new MemoryStream();
    report.SaveLayoutToXml(saved);
    saved.Position = 0;
    var loaded = new XtraReport();
    loaded.LoadLayoutFromXml(saved);
    edit((loaded.Parameters[0], loaded));
    Assert(ReportSpecTranslator.HasManualEdits(loaded) == edited, $"parameter {column}, changed: {what}", []);
}
var chatty = ReportSpecTranslator.ParseSpec("""Here it is: ```json {"masterView":"Orders","filter":" ","omitted":["sorting",""]} ``` Enjoy.""");
Assert(chatty is { MasterView: "Orders", Filter: null, Omitted: ["sorting"] }, "ParseSpec ignores text around the JSON and empty entries", []);

// 10. RPT-029: several lists under each master row.
const string TwoLists = """
    {"masterView":"Employees","pagePerMasterRow":false,"masterFields":[{"expression":"[LastName]"}],"levels":[],"totals":[],"lists":[
      {"title":"Orders","levels":[{"relation":"EmployeesOrders","columns":[{"expression":"[OrderDate]","header":"Date"}]}],"totals":[{"label":"Number","expression":"Count()","per":"Employees"}]},
      {"title":"Items","levels":[{"relation":"EmployeesOrders","columns":[{"expression":"[OrdersOrderItems].[Quantity]","header":"Quantity"}]}]}]}
    """;
var two = ReportSpecTranslator.ParseSpec(TwoLists)!;
var twoReport = ReportSpecTranslator.BuildReport(two, schema, "X", conn);
Assert(Issues(two).Count == 0, "two lists give no issue", Issues(two));
Assert(twoReport.Bands.OfType<DetailReportBand>().Select(b => b.DataMember).SequenceEqual(["Employees.EmployeesOrders", "Employees.EmployeesOrders"]), "two lists over the same relation are two bands side by side", []);
var bandNames = twoReport.AllControls<Band>().Select(b => b.Name).Where(b => b != "").ToList();
Assert(bandNames.Distinct().Count() == bandNames.Count, "their bands have different names", bandNames);
Assert(twoReport.Bands.OfType<DetailReportBand>().Last().Bands.OfType<DetailReportBand>().Single().DataMember == "Employees.EmployeesOrders.OrdersOrderItems", "a list gets its missing level too", []);
Assert(twoReport.Bands.OfType<DetailBand>().Single().Controls.OfType<XRTable>().Count() == 0, "with lists the master fields are not a table", []);
Assert(ReportSpecTranslator.ParseSpec(System.Text.Json.JsonSerializer.Serialize(two))!.Lists!.Count == 2, "the stored spec keeps the lists", []);
Assert(ReportSpecTranslator.ParseSpec("""{"masterView":"Employees","lists":[null]}""") == null
    && ReportSpecTranslator.ParseSpec("""{"masterView":"Employees","lists":[{"levels":[{"columns":[]}]}]}""") == null
    && ReportSpecTranslator.ParseSpec("""{"masterView":"Employees","lists":[{"totals":[{"label":"x"}]}]}""") == null, "ParseSpec fails the roll on a malformed list", []);
Fails(two with { Totals = [new TotalSpec("Number", "Count()", null, "Employees")] }, "the list it adds up");
Fails(two with { Lists = [new ListSpec("Empty", [], [])] }, "'Empty' prints nothing");
Fails(two with { Lists = [new ListSpec("Fields", [new LevelSpec("EmployeesOrders", [new FieldSpec("[OrderDate]", null, null)], [])], [])] }, "'Fields' prints nothing");
Assert(Issues(two with { Lists = [two.Lists![0], new ListSpec("Bad", [new LevelSpec("EmployeesOrders", [], [new ColumnSpec("[Nope]", "x", null, false)])], [])] }).Any(i => i.Contains("'Nope'")),
    "an unknown field in the second list is reported", []);

void Fails(ReportSpec s, string message)
{
    try { ReportSpecTranslator.BuildReport(s, schema, "X", conn); }
    catch (InvalidOperationException ex) { Assert(ex.Message.Contains(message), $"fails the roll: {message}", [ex.Message]); return; }
    Assert(false, $"fails the roll: {message}", []);
}

// AIModels (RPT-031 + Google): a model is offered when its provider has a key, and a missing key is named.
Assert(new AIModels("k", null, "k", null).Available is [ "claude-opus-5-5", .., "mistral-5-flash" ] both && !both.Any(m => m.StartsWith("gpt-")),
    "models are offered for the keys that are set", []);
Assert(new AIModels(null, null, "k", "mistral-5-flash").Available is ["mistral-5-flash"], "Mistral works as the only provider", []);
try { new AIModels("k", "k", null, "mistral-5-flash"); Assert(false, "a Mistral default without its key is refused", []); }
catch (InvalidOperationException ex) { Assert(ex.Message.Contains("Mistral:ApiKey"), "a missing Mistral key is named", [ex.Message]); }

var googleOnly = new AIModels(null, null, null, "gemini-helium", "k");
Assert(googleOnly.Available is ["gemini-helium"], "Google works as the only provider", googleOnly.Available);
Assert(googleOnly.FixIssuesModel == null
    && new AIModels("k", null, null, "gemini-helium", "k").FixIssuesModel == "claude-opus-5-5"
    && new AIModels(null, "k", null, "gemini-helium", "k").FixIssuesModel == "gpt-5.4-mini"
    && new AIModels("k", "k", "k", "mistral-5-flash").FixIssuesModel == "mistral-5-flash",
    "Fix Issues never runs on Gemini, stays on a Mistral default, and is off without a model that can do it", []);
try { new AIModels("k", "k", "k", "gemini-helium", null); Assert(false, "a Google default without its key is refused", []); }
catch (InvalidOperationException ex) { Assert(ex.Message.Contains("Google:ApiKey"), "a missing Google key is named", [ex.Message]); }

// Schema hygiene: ReportsTo is marked [AIVisible(false)] so it must not appear in schema text.
Assert(!schemaService.GenerateDataSourceSchema().Contains("ReportsToId"),
    "self-referencing [AIVisible(false)] Employee.ReportsTo is excluded from schema text", []);

// ExtractDataTypeName maps root DataMember back to the entity's CLR type.
Assert(SchemaSqlDataSourceFactory.ExtractDataTypeName(report, schema) == typeof(XafAIReportDesigner.Module.BusinessObjects.Invoice).FullName,
    "ExtractDataTypeName resolves Invoices to Invoice CLR type", [SchemaSqlDataSourceFactory.ExtractDataTypeName(report, schema)]);

// Multi-FK disambiguation: two FKs from the same owner table to the same target table get distinct relation names and FK columns.
var multiSchema = new SchemaInfo
{
    Entities =
    [
        new EntityInfo
        {
            Name = "Person", TableName = "People",
            Properties = [new EntityPropertyInfo { Name = "Name", ColumnName = "Name", ClrType = typeof(string) }],
        },
        new EntityInfo
        {
            Name = "Ticket", TableName = "Tickets",
            Properties = [new EntityPropertyInfo { Name = "Title", ColumnName = "Title", ClrType = typeof(string) }],
            Relationships =
            [
                new RelationshipInfo { PropertyName = "Creator", TargetEntity = "Person", IsCollection = false },
                new RelationshipInfo { PropertyName = "Assignee", TargetEntity = "Person", IsCollection = false },
            ],
        },
    ],
};
var multiRels = SchemaSqlDataSourceFactory.BuildRelationMap(multiSchema);
Assert(multiRels.TryGetValue(("Tickets", "TicketsCreator"), out var t1) && t1 == "People"
    && multiRels.TryGetValue(("Tickets", "TicketsAssignee"), out var t2) && t2 == "People"
    && multiRels.TryGetValue(("People", "PeopleTicketsCreator"), out var t3) && t3 == "Tickets"
    && multiRels.TryGetValue(("People", "PeopleTicketsAssignee"), out var t4) && t4 == "Tickets",
    "multiple FKs between the same two tables get disambiguated relation names", multiRels.Keys.Select(k => $"{k.Master}.{k.RelationName}"));
Assert(SchemaSqlDataSourceFactory.KeyColumnForRelation(multiSchema, "Tickets", "TicketsCreator") == "CreatorId"
    && SchemaSqlDataSourceFactory.KeyColumnForRelation(multiSchema, "Tickets", "TicketsAssignee") == "AssigneeId",
    "KeyColumnForRelation resolves each disambiguated relation to its own FK column", []);

Console.WriteLine("translator-check: all assertions passed");
return 0;

static IEnumerable<string> AllExpressions(XtraReport report)
{
    foreach (var control in report.AllControls<XRControl>())
        foreach (ExpressionBinding binding in control.ExpressionBindings)
            yield return binding.Expression;
}

static void Assert(bool ok, string what, IEnumerable<string> context)
{
    if (ok) { Console.WriteLine($"  ok   {what}"); return; }
    Console.WriteLine($"  FAIL {what}\n       " + string.Join("\n       ", context));
    Environment.Exit(1);
}
