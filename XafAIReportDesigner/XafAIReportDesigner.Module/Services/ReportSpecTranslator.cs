#nullable enable
using System.Drawing;
using System.Text.Json;
using System.Text.RegularExpressions;
using DevExpress.Data.Filtering;
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.DataAccess.Sql;
using DevExpress.Drawing;
using DevExpress.XtraReports.Parameters;
using DevExpress.XtraReports.UI;
using DevExpress.XtraReports.UI.CrossTab;

namespace XafAIReportDesigner.Module.Services
{
    public record ReportSpec(string Title, string MasterView, bool PagePerMasterRow,
        List<FieldSpec> MasterFields, List<LevelSpec> Levels, List<TotalSpec> Totals,
        string? Filter = null, ParameterSpec? Parameter = null, List<string>? Omitted = null, List<ChartSpec>? Charts = null,
        List<CrossTabSpec>? CrossTabs = null, List<ListSpec>? Lists = null);
    /// <summary>One of several separate lists under each master row (RPT-029), with levels and totals of its own.</summary>
    public record ListSpec(string? Title, List<LevelSpec> Levels, List<TotalSpec> Totals);
    /// <summary>One value over the rows of <paramref name="View"/>, split by one field; see <see cref="ChartBuilder"/>.</summary>
    /// <param name="Per">The master view: a chart per master row. Null: one at the end of the report, over all rows.</param>
    public record ChartSpec(string Type, string? Title, string? Per, string View, string Value, string By, string? Period, string? Format);
    /// <summary>One value with one or two fields down the side and one across the top; see <see cref="CrossTabBuilder"/>.</summary>
    /// <param name="Per">As for <see cref="ChartSpec"/>.</param>
    public record CrossTabSpec(string? Title, string? Per, string View, string Value, List<SplitSpec> Rows, SplitSpec Column, string? TotalLabel, string? Format);
    /// <summary>A field that a value is split by; dates by period.</summary>
    public record SplitSpec(string By, string? Period, string? Label);
    /// <summary>One value the user picks when the report opens, compared for equality with a column of the master view.</summary>
    public record ParameterSpec(string Column, string? Label);
    public record FieldSpec(string Expression, string? Label, string? Format);
    public record LevelSpec(string Relation, List<FieldSpec> HeaderFields, List<ColumnSpec> Columns);
    public record ColumnSpec(string Expression, string Header, string? Format, bool RightAlign);
    /// <param name="Per">The view or relation whose rows each get this total; null: see OwnerLevel.</param>
    public record TotalSpec(string Label, string Expression, string? Format, string? Per = null);

    /// <summary>
    /// Own AI report pipeline, deterministic half: an LLM (any provider) fills the
    /// <see cref="ReportSpec"/> JSON described by <see cref="BuildSystemPrompt"/>; this class
    /// translates the spec into an XtraReport using the binding rules proven against
    /// DevExpress 26.1 (see DOCS/DONE.md and the poc-own-pipeline branch history).
    /// </summary>
    public static class ReportSpecTranslator
    {
        private const string SpecInstructions = """
You produce a REPORT SPECIFICATION as strict JSON (no markdown fences, no commentary).

JSON shape:
{
  "title": string,
  "masterView": string,              // the view the report iterates (one page/section per row)
  "filter": string|null,             // which master rows: a condition on masterView's OWN columns, applied in the database, e.g. "[ShipCountry] = 'Germany' And [OrderDate] >= #2024-01-31#" or "[OrderDate] >= AddDays(LocalDateTimeToday(), -30)". Enum columns compare with their number. Null for all rows
  "parameter": {"column": string, "label": string} | null,   // ONE value the user picks each time the report opens, compared for equality with this masterView column, e.g. {"column": "Country", "label": "Country"}. Use it instead of a fixed value when the user wants to choose. Combined with filter by And
  "pagePerMasterRow": bool,
  "masterFields": [ {"expression": string, "label": string|null, "format": string|null} ],
  "levels": [                        // nested one-to-many drill-downs, outermost first; one entry per one-to-many step, also for a step that shows nothing itself (Invoices to OrderItems = InvoicesOrders, then OrdersOrderItems)
    {
      "relation": string,            // EXACTLY ONE relation name, valid from the previous level's entity (or from masterView for the first level)
      "headerFields": [ {"expression": string, "label": string|null, "format": string|null} ],  // INTERMEDIATE levels only: fields of this level's row, printed once per row of this level (e.g. per order). The INNERMOST level MUST use "headerFields": [] — everything it shows goes in columns.
      "columns": [ {"expression": string, "header": string, "format": string|null, "rightAlign": bool} ]  // table over THIS level's rows; only the innermost level's columns are rendered
    }
  ],
  "totals": [ {"label": string, "per": string|null, "expression": string, "format": string|null} ]   // "per": the VIEW whose rows each get their own total, see the rule below
  "lists": [ {"title": string, "levels": [as above], "totals": [as above]} ],   // ONLY when the user asks for two or more separate lists under each masterView row, see the list rule below. Usually []
  "charts": [ {"type": "bar"|"line"|"pie", "title": string, "per": string|null, "view": string, "value": string, "by": string, "period": "month"|"quarter"|"year"|null, "format": string|null} ],   // ONLY when the user asks for a chart, see the chart rule below. Usually []
  "crossTabs": [ {"title": string, "per": string|null, "view": string, "value": string, "rows": [ {"by": string, "period": "month"|"quarter"|"year"|null, "label": string} ], "column": {"by": string, "period": "month"|"quarter"|"year"|null}, "totalLabel": string, "format": string|null} ],   // ONLY when the user asks for a cross tab (pivot, matrix): one or two fields down the side and another across the top, see the cross tab rule below. Usually []
  "omitted": [string]                // what the user ASKED FOR and will not find in the printed report, each quoted from the request in the user's own words. Usually []. Never drop a requested part silently, never list something the user did not ask for, no remarks on how you built it
}

What a spec cannot do (list such requests in omitted): sorting, grouping, subtotals per period, filtering the rows of a level or filtering on related views, separate lists under the rows of a level, lists side by side, charts with more than one value or series, cross tabs with more than one value, more than two row fields or more than one column field, chart types other than bar, line and pie, data that is not in the schema below.

Expression rules (DevExpress criteria language):
- masterFields may use ONLY columns of the master view, e.g. [InvoiceNumber], or functions over them: FormatString('{0:d}', [InvoiceDate]).
- headerFields/columns of a level use that level's entity columns, and lookups via relation names: [OrdersCustomers].[CompanyName].
- A one-to-many relation in a column prints only the FIRST related row. Add a level for it instead.
- Computed columns may use + - * / and parentheses, e.g. [Quantity] * [UnitPrice] * (1 - [Discount] / 100).
- totals use aggregates over the innermost level's rows: Sum(expr), Count(), Avg(expr); literals allowed, e.g. Sum(...) * 0.21.
- "per" of a total answers "one total for each what?" in the user's words, as a view name: "at the bottom of each invoice: subtotal" and "invoice total" are "Invoices", also when the items sit under the invoice's orders (the total then covers ALL its orders); "order total" is "Orders". Never the innermost view. Null without levels.
- Two or more separate lists under each masterView row (per customer a list of the orders, and below it a list of all items ordered) go in "lists", in the order they print. Each has a title, its own "levels" starting from masterView, and its own "totals"; the report's own "levels" and "totals" are then []. Details of each row of a list (the items of each order, under that order) are a deeper level of that list, not a second list.
- A chart shows one value split by one field. "view" is the view whose rows are added up or counted: masterView or a view below it, also when the report has no table of it, e.g. "OrderItems" for revenue, "Orders" for a number of orders. "value" is one Sum(expr), Avg(expr) or Count() over those rows and "by" is one field (a person: the first and last name joined with + into one), both written from a row of "view", e.g. "by": "[OrderItemsOrders].[OrderDate]" with "period": "month". "period" is for dates only and required there. "per" is masterView for a chart per masterView row, null for one chart at the end of the report over everything; when the user does not say which, masterView if pagePerMasterRow, else null.
- A cross tab shows one value split by one or two fields down the side ("rows", the outer one first) and one field across the top ("column"), and adds its own totals. "per", "view", "value", "by" and "period" work as for a chart. "totalLabel" is the word for its totals, e.g. "Total".
- A report that is only a chart or a cross tab has "masterFields": [], "levels": [], "totals": [] and "pagePerMasterRow": false. Its masterView is the "view" of that chart or cross tab, or the view above it that has the column of the filter.
- A plain list (one row per record, no details) has "levels": [] and "pagePerMasterRow": false: masterFields are the columns of one table, with "label" as the column header, and totals cover the whole list.
- Use ONLY columns and relation names that exist in the schema below. Never invent fields.
- Never show raw ID/uuid columns. Do not repeat the same information in masterFields and headerFields.
- format values are FormatString placeholders such as "{0:n2}" or "{0:d}" (or null).
""";

        /// <summary>Layout-extension keys under which the spec travels with the report.</summary>
        public const string SpecExtensionKey = "XafAIReportDesigner.Spec";
        public const string PromptExtensionKey = "XafAIReportDesigner.Prompt";

        public static string BuildSystemPrompt(string schemaText) =>
            SpecInstructions + "\n\nDATABASE SCHEMA:\n" + schemaText;

        /// <summary>System prompt for spec-level modification: same contract, seeded with the current spec.</summary>
        public static string BuildModifySystemPrompt(string schemaText, string currentSpecJson) =>
            SpecInstructions +
            "\n\nCURRENT SPEC (the report as it exists now):\n" + currentSpecJson +
            "\n\nApply the user's requested change to the CURRENT SPEC. Keep everything not mentioned unchanged. " +
            "Output ONLY the complete updated JSON object." +
            "\n\nDATABASE SCHEMA:\n" + schemaText;

        public const string FingerprintExtensionKey = "XafAIReportDesigner.LayoutFingerprint";

        /// <summary>
        /// Embeds the spec (and originating prompt) in the report layout so it survives
        /// save/load, plus a fingerprint of the generated layout so Modify can tell whether
        /// the designer has been used on it since (RPT-015).
        /// </summary>
        public static void AttachSpec(XtraReport report, string specJson, string? prompt)
        {
            report.Extensions[SpecExtensionKey] = specJson;
            if (!string.IsNullOrEmpty(prompt)) report.Extensions[PromptExtensionKey] = prompt;
            report.Extensions[FingerprintExtensionKey] = LayoutFingerprint(report);
        }

        /// <summary>
        /// True when the layout no longer matches the fingerprint taken at generation time —
        /// i.e. someone edited it in the designer and a spec-level Modify would discard that.
        /// Reports without a fingerprint (generated before RPT-015) report false.
        /// </summary>
        public static bool HasManualEdits(XtraReport report) =>
            report.Extensions.TryGetValue(FingerprintExtensionKey, out var saved) &&
            !string.IsNullOrEmpty(saved) && saved != LayoutFingerprint(report);

        // ponytail: structural digest (control tree, bounds, text, bindings, data members and
        // filters), not the XML — the designer re-serializes layouts with cosmetic differences,
        // and DisplayName is set by the hosts after AttachSpec. Control NAMES are deliberately
        // excluded: the translator leaves them empty and the web designer assigns them on load,
        // so an untouched save would otherwise read as edited. Font/color-only edits are not
        // detected.
        private static string LayoutFingerprint(XtraReport report)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(report.DataMember).Append('|').Append(report.FilterString).Append('|');
            // Only when present: reports from before RPT-022 have neither and keep their fingerprint.
            foreach (var query in (report.DataSource as SqlDataSource)?.Queries.OfType<SelectQuery>() ?? [])
                if (!string.IsNullOrEmpty(query.FilterString))
                    sb.Append("filter:").Append(query.Name).Append(':').Append(query.FilterString).Append('|');
            foreach (var p in report.Parameters)
            {
                sb.Append(FormattableString.Invariant($"parameter:{p.Name}:{p.Description}:{p.Type}:{p.Value}:{p.Visible}:{p.MultiValue}:{p.AllowNull}:"));
                if (p.ValueSourceSettings is DynamicListLookUpSettings list)
                    sb.Append(FormattableString.Invariant($"{list.DataMember}:{list.ValueMember}:{list.DisplayMember}:{list.FilterString}"));
                else
                    sb.Append(p.ValueSourceSettings?.GetType().Name);
                sb.Append('|');
            }
            foreach (var control in report.AllControls<XRControl>())
            {
                // The web designer adds these on every save; what someone puts in them still counts.
                if (control is TopMarginBand or BottomMarginBand) continue;
                if (control is XRCrossTabCell) continue; // with its cross tab, below
                var b = control.BoundsF;
                // Follows from the content and is not saved: a tall one is back at 100 after loading (RPT-026).
                if (control is DetailReportBand) b.Height = 100;
                sb.Append(control.GetType().Name).Append(':')
                  .Append(FormattableString.Invariant($"{b.X},{b.Y},{b.Width},{b.Height}"))
                  .Append(':').Append(control.Text).Append(':');
                if (control is DetailReportBand band)
                    sb.Append(band.DataMember).Append(':').Append(band.FilterString).Append(':');
                foreach (ExpressionBinding binding in control.ExpressionBindings)
                    sb.Append(binding.PropertyName).Append('=').Append(binding.Expression).Append(';');
                if (control is XRCrossTab crossTab)
                {
                    sb.Append(crossTab.DataMember).Append(';').Append(crossTab.FilterString).Append(';');
                    foreach (var field in crossTab.RowFields.Cast<CrossTabGroupFieldBase>().Concat(crossTab.ColumnFields))
                        sb.Append(field.GetType().Name).Append(field.FieldName).Append(field.GroupInterval).Append(field.SortOrder).Append(';');
                    foreach (var field in crossTab.DataFields) sb.Append(field.FieldName).Append(field.SummaryType).Append(field.SummaryDisplayType).Append(';');
                    // By position: the web designer saves the cells in another order.
                    foreach (var cell in crossTab.Cells.Cast<XRCrossTabCell>().OrderBy(c => c.RowIndex).ThenBy(c => c.ColumnIndex))
                        sb.Append(FormattableString.Invariant($"{cell.RowIndex},{cell.ColumnIndex},{cell.WidthF},{cell.HeightF}:{cell.Text}:{cell.TextFormatString};"));
                }
                if (control is XRChart chart)
                {
                    sb.Append(chart.DataMember).Append(';');
                    foreach (DevExpress.XtraCharts.ChartTitle title in chart.Titles) sb.Append(title.Text).Append(';');
                    foreach (DevExpress.XtraCharts.Series series in chart.Series)
                        sb.Append(series.View.GetType().Name).Append(series.ArgumentDataMember).Append(series.FilterString)
                          .Append(series.DateTimeSummaryOptions.MeasureUnit).Append(series.DateTimeSummaryOptions.SummaryFunction)
                          .Append(series.QualitativeSummaryOptions.SummaryFunction).Append(';');
                }
                sb.Append('|');
            }
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(sb.ToString())));
        }

        /// <summary>Returns the embedded spec JSON, or null for reports not generated by this pipeline.</summary>
        public static string? TryGetSpec(XtraReport report) =>
            report.Extensions.TryGetValue(SpecExtensionKey, out var json) && !string.IsNullOrWhiteSpace(json) ? json : null;

        /// <summary>
        /// Parses the LLM response into a spec; returns null if it is not valid JSON of the
        /// required shape. A positional record deserializes "{}" without complaint (every
        /// member null), so the shape is checked here rather than letting BuildReport NRE.
        /// Missing collections become empty; a missing masterView is a parse failure. Text around
        /// the JSON object (fences, a sentence before it) is ignored.
        /// </summary>
        public static ReportSpec? ParseSpec(string rawResponse)
        {
            var (start, end) = (rawResponse.IndexOf('{'), rawResponse.LastIndexOf('}'));
            if (start < 0 || end < start) return null;
            ReportSpec? spec;
            try
            {
                spec = JsonSerializer.Deserialize<ReportSpec>(rawResponse[start..(end + 1)],
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException)
            {
                return null;
            }
            if (spec == null || string.IsNullOrWhiteSpace(spec.MasterView)) return null;
            // A missing collection is fine (empty); a supplied entry without its expression /
            // relation is malformed and fails the roll, so the retry feedback fires instead of
            // the entry silently vanishing from the report.
            var masterFields = spec.MasterFields ?? [];
            var levels = spec.Levels ?? [];
            var totals = spec.Totals ?? [];
            var lists = spec.Lists ?? [];
            if (lists.Any(l => l == null)) return null;
            if (masterFields.Any(f => string.IsNullOrWhiteSpace(f?.Expression)) ||
                totals.Concat(lists.SelectMany(l => l.Totals ?? [])).Any(t => string.IsNullOrWhiteSpace(t?.Expression)) ||
                (spec.Charts ?? []).Any(c => string.IsNullOrWhiteSpace(c?.View) || string.IsNullOrWhiteSpace(c.Value) || string.IsNullOrWhiteSpace(c.By)) ||
                (spec.CrossTabs ?? []).Any(c => string.IsNullOrWhiteSpace(c?.View) || string.IsNullOrWhiteSpace(c.Value) || string.IsNullOrWhiteSpace(c.Column?.By) ||
                    c.Rows is not { Count: > 0 } || c.Rows.Any(r => string.IsNullOrWhiteSpace(r?.By))) ||
                levels.Concat(lists.SelectMany(l => l.Levels ?? [])).Any(l => string.IsNullOrWhiteSpace(l?.Relation) ||
                    (l.HeaderFields ?? []).Any(f => string.IsNullOrWhiteSpace(f?.Expression)) ||
                    (l.Columns ?? []).Any(c => string.IsNullOrWhiteSpace(c?.Expression))))
                return null;
            return spec with
            {
                Title = spec.Title ?? "",
                Filter = string.IsNullOrWhiteSpace(spec.Filter) ? null : spec.Filter,
                Parameter = string.IsNullOrWhiteSpace(spec.Parameter?.Column) ? null : spec.Parameter,
                Omitted = (spec.Omitted ?? []).Where(o => !string.IsNullOrWhiteSpace(o)).ToList(),
                MasterFields = masterFields,
                Levels = Filled(levels),
                Totals = Labelled(totals),
                Lists = lists.Select(l => l with { Levels = Filled(l.Levels ?? []), Totals = Labelled(l.Totals ?? []) }).ToList(),
            };

            static List<LevelSpec> Filled(List<LevelSpec> levels) => levels.Select(l => l with
            {
                HeaderFields = l.HeaderFields ?? [],
                Columns = (l.Columns ?? []).Select(c => c with { Header = c.Header ?? "" }).ToList(),
            }).ToList();
            static List<TotalSpec> Labelled(List<TotalSpec> totals) => totals.Select(t => t with { Label = t.Label ?? "" }).ToList();
        }

        public static XtraReport BuildReport(ReportSpec spec, SchemaInfo schema,
            string connectionName, DataConnectionParametersBase connectionParams)
        {
            const float Portrait = 650, Landscape = 1000;
            var landscape = false;
            if (spec.CrossTabs?.Count > 0)
            {
                // Over all values the user can pick: nobody has picked one yet.
                using var trial = Build(spec with { Parameter = null }, schema, connectionName, connectionParams, Portrait);
                landscape = CrossTabBuilder.IsTooWide(trial, spec, Portrait);
            }
            var report = Build(spec, schema, connectionName, connectionParams, landscape ? Landscape : Portrait);
            if (landscape)
            {
                report.Landscape = true;
                report.Margins = new DevExpress.Drawing.DXMargins(50, 50, report.Margins.Top, report.Margins.Bottom);
            }
            return report;
        }

        private static XtraReport Build(ReportSpec spec, SchemaInfo schema,
            string connectionName, DataConnectionParametersBase connectionParams, float PageWidth)
        {
            // The report's own levels are the first list, the one without a title.
            var lists = (spec.Lists ?? []).ToList();
            if (spec.Levels.Count > 0) lists.Insert(0, new ListSpec(null, spec.Levels, spec.Totals));
            else if (lists.Count > 0 && spec.Totals.Count > 0)
                throw new InvalidOperationException("With \"lists\", a total belongs in the \"totals\" of the list it adds up; the report's own \"totals\" must be [].");

            var dataSource = SchemaSqlDataSourceFactory.Create(schema, connectionName, connectionParams);
            var report = new XtraReport { DataSource = dataSource, DataMember = spec.MasterView };

            var header = new ReportHeaderBand { HeightF = 40 };
            header.Controls.Add(new XRLabel
            {
                Text = spec.Title, WidthF = PageWidth, HeightF = 30,
                Font = new DXFont("Segoe UI", 16, DXFontStyle.Bold),
            });
            report.Bands.Add(header);

            // Master fields: once per master row, in the report's own detail band.
            var relations = SchemaSqlDataSourceFactory.BuildRelationMap(schema);
            var columns = SchemaSqlDataSourceFactory.BuildColumnMap(schema);

            var rootFields = new List<FieldSpec>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var field in spec.MasterFields)
            {
                var repaired = field with { Expression = RepairChains(field.Expression, spec.MasterView, relations, columns) };
                if (seen.Add(repaired.Expression)) rootFields.Add(repaired);
            }
            // Without levels and page breaks the report is a list: one table row per master row (RPT-017).
            // ponytail: more than about 8 columns gets cramped, like the table of a level.
            DetailBand rootDetail;
            // A chart or cross tab between the rows breaks a table.
            var chartPerRow = (spec.Charts ?? []).Select(c => c.Per).Concat((spec.CrossTabs ?? []).Select(c => c.Per)).Any(per => !string.IsNullOrWhiteSpace(per));
            // A report of only a chart or cross tab at the end would get a blank page per row.
            if (lists.Count == 0 && rootFields.Count == 0 && !chartPerRow) spec = spec with { PagePerMasterRow = false };
            if (lists.Count == 0 && !spec.PagePerMasterRow && !chartPerRow && rootFields.Count > 0)
            {
                var listColumns = rootFields.Select(AsColumn).ToList();
                var listHeader = new GroupHeaderBand { HeightF = 26, Name = "hdr_" + spec.MasterView, RepeatEveryPage = true };
                listHeader.Controls.Add(BuildRow(listColumns, PageWidth, isHeader: true));
                report.Bands.Add(listHeader);
                rootDetail = new DetailBand { HeightF = 24 };
                rootDetail.Controls.Add(BuildRow(listColumns, PageWidth, isHeader: false));
            }
            else
            {
                rootDetail = FieldsBand(rootFields, PageWidth);
            }
            report.Bands.Add(rootDetail);

            // The views the report reads; the others leave the data source below (RPT-022).
            var views = new HashSet<string> { spec.MasterView };
            var readsParentRow = false;
            foreach (var field in rootFields) Use(field.Expression, spec.MasterView);

            var collections = SchemaSqlDataSourceFactory.BuildCollectionRelations(schema);
            var listEntities = new List<List<string>>();
            foreach (var list in lists) listEntities.Add(AddList(list, number: listEntities.Count + 1));

            if (lists.Count == 0 && spec.Totals.Count > 0)
            {
                // No level to total per: the totals cover all master rows.
                var (_, totals) = ResolveLevels(spec, relations, columns, collections);
                if (totals.FirstOrDefault(t => !string.IsNullOrWhiteSpace(t.Per) && t.Per != spec.MasterView) is TotalSpec unknown)
                    throw new InvalidOperationException($"Total '{unknown.Label}': \"per\" is '{unknown.Per}', but the report has no levels.");
                foreach (var total in totals) Use(total.Expression, spec.MasterView);
                report.Bands.Add(TotalsBand(new ReportFooterBand(), totals, PageWidth));
            }

            if (spec.PagePerMasterRow)
                // On the master row itself: a level that prints nothing cannot carry the break.
                rootDetail.PageBreak = PageBreak.BeforeBandExceptFirstEntry;

            if (!readsParentRow) SchemaSqlDataSourceFactory.KeepOnly(dataSource, views);
            ChartBuilder.Add(report, schema, spec, listEntities, PageWidth);
            CrossTabBuilder.Add(report, schema, spec, listEntities, PageWidth);
            SchemaSqlDataSourceFactory.SelectMasterRows(report, schema, spec.Filter, spec.Parameter);
            return report;

            // The bands of one list, below those of the lists before it; returns the entities of its levels.
            List<string> AddList(ListSpec list, int number)
            {
                // Models also put the table on a middle level and leave the innermost one without columns,
                // which printed no rows at all. The empty levels go; ResolveLevels adds what is needed.
                var tableLevel = list.Levels.FindLastIndex(l => l.Columns.Count > 0);
                if (tableLevel < 0 && list.Levels.SkipLast(1).All(l => l.HeaderFields.Count == 0))
                    throw new InvalidOperationException($"The list {(string.IsNullOrWhiteSpace(list.Title) ? "" : $"'{list.Title}' ")}prints nothing: its innermost level needs \"columns\".");
                var part = spec with { Levels = tableLevel < 0 ? list.Levels : list.Levels.Take(tableLevel + 1).ToList(), Totals = list.Totals };
                var (levels, totals) = ResolveLevels(part, relations, columns, collections);
                var suffix = number == 1 ? "" : "_" + number; // two lists can read the same relation

                // Levels that print nothing themselves do not split the table: its header goes above them.
                var headerLevel = levels.Count - 1;
                while (headerLevel > 0 && levels[headerLevel - 1].Level.HeaderFields.Count == 0) headerLevel--;

                // One DetailReportBand per level, each NESTED in the previous one. A single band with the
                // full path iterates only the FIRST row of an intermediate level, so every other order of a
                // customer vanished without a warning (RPT-018). DataMember is the absolute path from the
                // master view, also for a nested band; the explicit DataSource is needed on every band,
                // without it only the first detail row prints.
                var bands = new List<DetailReportBand>();
                var path = spec.MasterView;
                for (int i = 0; i < levels.Count; i++)
                {
                    var level = levels[i].Level;
                    path += "." + level.Relation;
                    var band = new DetailReportBand
                    {
                        Name = "level_" + level.Relation + suffix,
                        DataSource = report.DataSource,
                        DataMember = path,
                    };
                    // A row without children prints nothing here, not one blank child row.
                    band.ReportPrintOptions.PrintOnEmptyDataSource = false;

                    var hasTitle = !string.IsNullOrWhiteSpace(list.Title);
                    if (i == 0 && (hasTitle || number > 1))
                    {
                        // Above the column headers (a higher level is further out), and not alone at the bottom of a page.
                        var title = new GroupHeaderBand { Name = "title_" + level.Relation + suffix, HeightF = hasTitle ? 34 : 12, Level = 1, GroupUnion = GroupUnion.WithFirstDetail };
                        if (hasTitle) title.Controls.Add(new XRLabel { Text = list.Title, WidthF = PageWidth, HeightF = 22, TopF = 10, Font = new DXFont("Segoe UI", 11, DXFontStyle.Bold) });
                        band.Bands.Add(title);
                    }

                    var tableColumns = levels[^1].Level.Columns;
                    if (i == headerLevel && tableColumns.Count > 0)
                    {
                        var columnsHeader = new GroupHeaderBand { HeightF = 26, Name = "hdr_" + level.Relation + suffix };
                        if (lists.Count > 1) columnsHeader.GroupUnion = GroupUnion.WithFirstDetail;
                        columnsHeader.Controls.Add(BuildRow(tableColumns, PageWidth, isHeader: true));
                        band.Bands.Add(columnsHeader);
                    }

                    if (i < levels.Count - 1)
                    {
                        var fields = FieldsBand(level.HeaderFields, PageWidth);
                        // A row that prints nothing does not hold the title; with the rows below it, it does.
                        fields.KeepTogetherWithDetailReports = lists.Count > 1;
                        band.Bands.Add(fields);
                    }
                    else
                    {
                        // ponytail: the innermost level's headerFields have no band to live in (its rows ARE
                        // the table) — the prompt forbids them; if a model still emits them they are dropped.
                        var detail = new DetailBand { HeightF = tableColumns.Count > 0 ? 24 : 0 };
                        if (tableColumns.Count > 0) detail.Controls.Add(BuildRow(tableColumns, PageWidth, isHeader: false));
                        band.Bands.Add(detail);
                    }
                    (bands.Count > 0 ? bands[^1].Bands : report.Bands).Add(band);
                    bands.Add(band);
                }

                foreach (var (level, entity) in levels)
                {
                    views.Add(entity);
                    foreach (var expression in level.HeaderFields.Select(f => f.Expression).Concat(level.Columns.Select(c => c.Expression)))
                        Use(expression, entity);
                }

                // A total per row of level N (-1 is the master row) sits in the footer of the band below it.
                foreach (var group in totals.GroupBy(t => OwnerLevel(t, part, levels)))
                {
                    var rows = group.Select(t => t with { Expression = TotalExpression(t.Expression, group.Key, spec.MasterView, levels, relations) }).ToList();
                    foreach (var total in rows) Use(total.Expression, levels[group.Key + 1].Entity);
                    bands[group.Key + 1].Bands.Add(TotalsBand(new GroupFooterBand(), rows, PageWidth));
                }
                return levels.Select(l => l.Entity).ToList();
            }

            void Use(string expression, string entity)
            {
                // The walk skips ^ paths (the parent row), so what they read is not known: keep every view.
                readsParentRow |= expression.Contains('^');
                foreach (var p in FieldPathRewriter.Paths(expression, entity, relations))
                {
                    var view = p.Entity;
                    foreach (var segment in p.Path.Split('.'))
                        if (relations.TryGetValue((view, segment), out var next)) views.Add(view = next);
                }
            }
        }

        /// <summary>A master field as a table column; numbers, recognized by their format, align right.</summary>
        private static ColumnSpec AsColumn(FieldSpec field)
        {
            var format = Regex.Replace(field.Format ?? "", @"^\{0:|\}$", "");
            return new ColumnSpec(field.Expression,
                string.IsNullOrWhiteSpace(field.Label) ? Regex.Replace(field.Expression, @"^.*[\[.]|\].*$", "") : field.Label,
                field.Format, RightAlign: Regex.IsMatch(format, @"^[cnfpCNFP]\d*$|[0#]"));
        }

        private static Band TotalsBand(Band footer, List<TotalSpec> totals, float pageWidth)
        {
            footer.HeightF = totals.Count * 22 + 8;
            float y = 4;
            foreach (var total in totals)
            {
                var font = new DXFont("Segoe UI", 9.75f, total == totals[^1] ? DXFontStyle.Bold : DXFontStyle.Regular);
                footer.Controls.Add(new XRLabel
                {
                    Text = total.Label, WidthF = 200, HeightF = 20, TopF = y, LeftF = pageWidth - 360,
                    TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,
                    Font = font,
                });
                // Aggregates must be the TOP-LEVEL expression (a FormatString wrapper defeats
                // summary evaluation) — format goes in TextFormatString, the proven DX shape.
                var value = new XRLabel
                {
                    WidthF = 160, HeightF = 20, TopF = y, LeftF = pageWidth - 160,
                    TextAlignment = DevExpress.XtraPrinting.TextAlignment.MiddleRight,
                    Font = font,
                    TextFormatString = NormalizeFormat(total.Format) ?? "{0:n2}",
                };
                value.ExpressionBindings.Add(new ExpressionBinding("Text", total.Expression));
                footer.Controls.Add(value);
                y += 22;
            }
            return footer;
        }

        /// <summary>
        /// The spec's levels with their entities and repaired expressions, plus the repaired totals.
        /// A column that steps through a one-to-many relation ([OrdersOrderItems].[Quantity] on an
        /// order row) prints the FIRST related row only, so the table gets the missing level instead
        /// (RPT-023). Columns into two different collections cannot share a table; those stay as they
        /// are and ValidateBindings reports them.
        /// </summary>
        private static (List<(LevelSpec Level, string Entity)> Levels, List<TotalSpec> Totals) ResolveLevels(ReportSpec spec,
            Dictionary<(string, string), string> relations, Dictionary<string, HashSet<string>> columns, HashSet<(string, string)> collections)
        {
            var levels = new List<(LevelSpec Level, string Entity)>();
            var entity = spec.MasterView;
            foreach (var level in spec.Levels)
            {
                if (relations.TryGetValue((entity, level.Relation), out var target)) entity = target;
                levels.Add((level with
                {
                    HeaderFields = level.HeaderFields.Select(f => f with { Expression = Repair(f.Expression) }).ToList(),
                    Columns = level.Columns.Select(c => c with { Expression = Repair(c.Expression) }).ToList(),
                }, entity));
            }
            var totals = spec.Totals
                .Select(t => t with { Expression = Repair(Regex.Replace(t.Expression, @"\bsum(Sum|Count|Avg|Min|Max)\b", "$1")) })
                .ToList();

            while (levels.Count > 0 && MissingRelation() is string relation)
            {
                var level = levels[^1].Level;
                var child = relations[(entity, relation)];
                var back = LookupTo(entity, child, relations);
                string ToChild(string expression) => FieldPathRewriter.Rewrite(expression, entity, relations, p =>
                    p.Nested ? p.Path : p.Path.StartsWith(relation + ".") ? p.Path[(relation.Length + 1)..] : back + "." + p.Path);

                totals = totals.Select(t => t with { Expression = ToChild(t.Expression) }).ToList();
                levels[^1] = (level with { Columns = [] }, entity);
                levels.Add((new LevelSpec(relation, [],
                    level.Columns.Select(c => c with { Expression = ToChild(c.Expression) }).ToList()), child));
                entity = child;
            }
            return (levels, totals);

            string Repair(string expression) => RepairChains(expression, entity, relations, columns);

            // The one collection the table's columns step into; null when there is none or no single one.
            string? MissingRelation()
            {
                var paths = levels[^1].Level.Columns.SelectMany(c => FieldPathRewriter.Paths(c.Expression, entity, relations)).ToList();
                var steps = paths.Where(p => p.Path.Contains('.')).Select(p => p.Path.Split('.')[0])
                    .Where(s => collections.Contains((entity, s))).Distinct().ToList();
                return steps.Count == 1 && !paths.Any(p => p.InAggregate || p.IsCollection) ? steps[0] : null;
            }
        }

        /// <summary>The relation that leads from a detail entity back to its single master row.</summary>
        internal static string? LookupTo(string master, string detail, Dictionary<(string, string), string> relations) =>
            relations.Keys.FirstOrDefault(k => k.Item1 == detail && relations[k] == master).Item2;

        /// <summary>
        /// Index of the level whose rows the total belongs to; -1 is the master row. Without "per"
        /// (specs from before RPT-023) that is the level above the innermost one the spec names.
        /// </summary>
        private static int OwnerLevel(TotalSpec total, ReportSpec spec, List<(LevelSpec Level, string Entity)> levels)
        {
            if (string.IsNullOrWhiteSpace(total.Per)) return spec.Levels.Count - 2;
            if (total.Per == spec.MasterView) return -1;
            // Models also write the view ("Orders") for the relation that lists it ("CustomersOrders").
            var owner = levels.FindIndex(l => l.Level.Relation == total.Per || l.Entity == total.Per);
            // One level: whatever "per" says, only the master row can own the total.
            if (owner == 0 && levels.Count == 1) return -1;
            // Guessing would print a wrong total without a warning; the pipeline rolls again instead.
            if (owner < 0 || owner == levels.Count - 1) throw new InvalidOperationException(
                $"Total '{total.Label}': \"per\" is '{total.Per}', which is neither the master view nor a level above the innermost one.");
            return owner;
        }

        /// <summary>
        /// Aggregates over the innermost rows, for a footer that may sit several levels higher:
        /// Sum(x) per invoice becomes Sum([OrdersOrderItems].Sum(x)) over the invoice's orders.
        /// </summary>
        private static string TotalExpression(string expression, int owner, string masterView,
            List<(LevelSpec Level, string Entity)> levels, Dictionary<(string, string), string> relations)
        {
            return RootAggregateRewriter.Rewrite(expression, aggregate =>
            {
                var (type, value, condition) = (aggregate.AggregateType, aggregate.AggregatedExpression, aggregate.Condition);
                var row = levels.Count - 1;

                // Sum([OrderItemsOrders].[Freight]) over the items counts an order's freight once per
                // item. When every field belongs to the row above, aggregate over those rows.
                while (row > owner && LookupTo(row == 0 ? masterView : levels[row - 1].Entity, levels[row].Entity, relations) is string up)
                {
                    var paths = new List<FieldPath>();
                    Walk(value, p => { paths.Add(p); return p.Path; });
                    Walk(condition, p => { paths.Add(p); return p.Path; });
                    paths.RemoveAll(p => p.Nested);
                    if (paths.Count == 0 || !paths.All(p => p.Path.StartsWith(up + "."))) break;
                    // The field is on the total's own row: one value, whatever the number of rows.
                    if (row == owner + 1) return type == Aggregate.Sum ? AggregateOperand.TopLevel(Aggregate.Max, value) : aggregate;
                    string Strip(FieldPath p) => p.Nested ? p.Path : p.Path[(up.Length + 1)..];
                    (value, condition) = (Walk(value, Strip), Walk(condition, Strip));
                    row--;
                }

                if (row == owner + 1)
                    return row == levels.Count - 1 ? aggregate : new AggregateOperand(null, value, type, condition);
                return type switch
                {
                    Aggregate.Sum or Aggregate.Count or Aggregate.Min or Aggregate.Max => Nest(type, condition),
                    // Not an average of averages. 1.0: DevExpress divides two integers as integers.
                    Aggregate.Avg => new BinaryOperator(
                        new BinaryOperator(Nest(Aggregate.Sum, condition), new OperandValue(1.0), BinaryOperatorType.Multiply),
                        Nest(Aggregate.Count, CriteriaOperator.And(condition, new NotOperator(new NullOperator(value)))),
                        BinaryOperatorType.Divide),
                    _ => throw new InvalidOperationException($"Total '{expression}': {type} cannot run over nested levels."),
                };

                CriteriaOperator Walk(CriteriaOperator part, Func<FieldPath, string> rewrite) =>
                    FieldPathRewriter.Rewrite(part, levels[row].Entity, relations, rewrite);

                CriteriaOperator Nest(Aggregate inner, CriteriaOperator filter)
                {
                    var outer = inner is Aggregate.Min or Aggregate.Max ? inner : Aggregate.Sum;
                    CriteriaOperator nested = new AggregateOperand(new OperandProperty(levels[row].Level.Relation),
                        inner == Aggregate.Count ? null : value, inner, filter);
                    for (int i = row - 1; i > owner + 1; i--)
                        nested = new AggregateOperand(new OperandProperty(levels[i].Level.Relation), nested, outer, null);
                    return AggregateOperand.TopLevel(outer, nested);
                }
            });
        }

        private static XRTable BuildRow(List<ColumnSpec> columns, float pageWidth, bool isHeader)
        {
            var table = new XRTable { WidthF = pageWidth, HeightF = isHeader ? 24 : 22 };
            var row = new XRTableRow();
            table.Rows.Add(row);
            // The first TEXT column (not right-aligned) gets double weight — descriptions
            // need the room regardless of where the user ordered them.
            int wideIndex = Math.Max(0, columns.FindIndex(c => !c.RightAlign));
            float unit = pageWidth / (columns.Count + 1);
            for (int i = 0; i < columns.Count; i++)
            {
                var column = columns[i];
                var cell = new XRTableCell
                {
                    WidthF = i == wideIndex ? unit * 2 : unit,
                    Font = new DXFont("Segoe UI", 9.75f, isHeader ? DXFontStyle.Bold : DXFontStyle.Regular),
                    TextAlignment = column.RightAlign
                        ? DevExpress.XtraPrinting.TextAlignment.MiddleRight
                        : DevExpress.XtraPrinting.TextAlignment.MiddleLeft,
                    Padding = new DevExpress.XtraPrinting.PaddingInfo(4, 4, 2, 2),
                };
                if (isHeader)
                {
                    cell.Text = column.Header;
                    cell.BackColor = Color.WhiteSmoke;
                }
                else
                {
                    cell.ExpressionBindings.Add(new ExpressionBinding("Text", Formatted(column.Expression, column.Format)));
                }
                row.Cells.Add(cell);
            }
            return table;
        }

        private static string WithLabel(FieldSpec field)
        {
            var expr = Formatted(field.Expression, field.Format);
            return string.IsNullOrEmpty(field.Label) ? expr : $"{Literal(field.Label + ": ")} + {expr}";
        }

        /// <summary>Criteria-language string constant: apostrophes are doubled (DX "Criteria Language Syntax").</summary>
        private static string Literal(string text) => "'" + text.Replace("'", "''") + "'";

        // Models emit bare .NET formats ("c2", "n2") as often as placeholders — normalize.
        private static string? NormalizeFormat(string? format) =>
            string.IsNullOrEmpty(format) ? null : format.Contains("{0") ? format : "{0:" + format + "}";

        private static string Formatted(string expression, string? format) =>
            NormalizeFormat(format) is string f ? $"FormatString({Literal(f)}, {expression})" : expression;

        /// <summary>A detail band with one labelled line per field.</summary>
        private static DetailBand FieldsBand(List<FieldSpec> fields, float pageWidth)
        {
            var band = new DetailBand { HeightF = fields.Count > 0 ? fields.Count * 22 + 8 : 0 };
            float y = 4;
            foreach (var field in fields)
            {
                var label = new XRLabel { WidthF = pageWidth, HeightF = 20, TopF = y, Font = new DXFont("Segoe UI", 9.75f) };
                label.ExpressionBindings.Add(new ExpressionBinding("Text", WithLabel(field)));
                band.Controls.Add(label);
                y += 22;
            }
            return band;
        }

        /// <summary>
        /// Deterministic repair: for every field chain that does not resolve from the given
        /// context entity, drop redundant leading segments or BFS the relation graph for the
        /// shortest prefix path that makes it resolve. The LLM supplies intent; this
        /// guarantees resolvability.
        /// ponytail: heuristic with a known ceiling — a chain that doubles back through a
        /// one-to-many hop inside a scalar expression ([ProductsOrderItems].[ProductsOrderItems]…)
        /// is ambiguous by construction (DX reads the first related row there anyway); the
        /// repair picks the shortest resolvable reading and does not try to tell them apart.
        /// </summary>
        internal static string RepairChains(string expression, string contextEntity,
            Dictionary<(string, string), string> relations, Dictionary<string, HashSet<string>> columns)
        {
            // The rows of [Relation].Sum(...) are not guessed: a wrong one is reported by validation.
            return FieldPathRewriter.Rewrite(expression, contextEntity, relations,
                p => p.IsCollection ? p.Path : RepairPath(p.Entity, p.Path));

            string RepairPath(string context, string path)
            {
                var segments = path.Split('.');
                if (Resolves(context, segments)) return path;

                // Over-qualified chain whose remainder still names a relation: drop the
                // redundant leading segments ([OrdersOrderItems].[OrderItemsProducts].[UnitPrice]
                // from OrderItems → [OrderItemsProducts].[UnitPrice]). The remainder carries
                // its own relation, so the intent survives.
                for (int k = 1; k < segments.Length - 1; k++)
                    if (Resolves(context, segments[k..]))
                        return string.Join(".", segments[k..]);

                // Wrong-direction relation segment (e.g. [ProductsOrderItems] used from
                // OrderItems): swap for the relation from the current entity to the
                // misused name's master entity, then re-check. This runs BEFORE dropping
                // down to a bare column: [ProductsOrderItems].[UnitPrice] means the
                // product's price, and a bare [UnitPrice] would silently bind the order
                // line's price instead (RPT-012).
                if (RepairSegments(context, segments) is string[] fixedSegments)
                    return string.Join(".", fixedSegments);

                // Last resort before the graph search: the bare column resolves locally.
                if (Resolves(context, segments[^1..]))
                    return segments[^1];

                // BFS for the shortest relation path whose end entity resolves the chain.
                var queue = new Queue<(string Entity, List<string> Path)>();
                var visited = new HashSet<string> { context };
                queue.Enqueue((context, new List<string>()));
                while (queue.Count > 0)
                {
                    var (entity, pathSoFar) = queue.Dequeue();
                    foreach (var ((master, relationName), target) in relations.Select(kv => (kv.Key, kv.Value)))
                    {
                        if (master != entity || !visited.Add(target)) continue;
                        var candidate = new List<string>(pathSoFar) { relationName };
                        if (candidate.Count > 3) continue;
                        if (Resolves(target, segments))
                            return string.Join(".", candidate) + "." + path;
                        queue.Enqueue((target, candidate));
                    }
                }
                return path; // unresolvable — validation will flag it
            }

            bool Resolves(string entity, string[] segments)
            {
                for (int i = 0; i < segments.Length; i++)
                {
                    var isLast = i == segments.Length - 1;
                    if (relations.TryGetValue((entity, segments[i]), out var next)) { entity = next; continue; }
                    if (isLast && columns.TryGetValue(entity, out var cols) && cols.Contains(segments[i])) return true;
                    return false;
                }
                return true;
            }

            string[]? RepairSegments(string entity, string[] segments)
            {
                var result = (string[])segments.Clone();
                for (int i = 0; i < result.Length; i++)
                {
                    var isLast = i == result.Length - 1;
                    if (relations.TryGetValue((entity, result[i]), out var next)) { entity = next; continue; }
                    if (isLast && columns.TryGetValue(entity, out var cols) && cols.Contains(result[i])) return result;

                    // Segment is a relation defined on some OTHER entity: find the relation
                    // from here to that entity and substitute it.
                    var seg = result[i];
                    var misusedMaster = relations.Keys.FirstOrDefault(k => k.Item2 == seg).Item1;
                    if (misusedMaster == null) return null;
                    var replacement = relations.Keys.FirstOrDefault(k => k.Item1 == entity && relations[k] == misusedMaster).Item2;
                    if (replacement == null) return null;
                    result[i] = replacement;
                    entity = misusedMaster;
                }
                return result;
            }
        }
    }
}
