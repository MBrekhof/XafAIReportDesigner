#nullable enable
using System.Drawing;
using System.Text.RegularExpressions;
using DevExpress.Data.Filtering;
using DevExpress.DataAccess.Sql;
using DevExpress.Drawing;
using DevExpress.XtraCharts;
using DevExpress.XtraPrinting;
using DevExpress.XtraReports.UI;
using DevExpress.XtraReports.UI.CrossTab;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>
    /// Adds the cross tabs of a <see cref="ReportSpec"/> to a report (RPT-028), each over its own
    /// <see cref="ViewQuery"/>: one value, one or two fields down the side, one across the top, with totals.
    /// </summary>
    internal static class CrossTabBuilder
    {
        private const float ValueWidth = 58; // twelve months, a total and two row fields fit on a landscape page
        private const float RowHeight = 20;

        public static void Add(XtraReport report, SchemaInfo schema, ReportSpec spec, List<List<string>> listEntities, float pageWidth)
        {
            var dataSource = (SqlDataSource)report.DataSource;
            var number = 0;
            foreach (var crossTab in spec.CrossTabs ?? [])
            {
                var name = "CrossTab" + ++number;
                var perMaster = !string.IsNullOrWhiteSpace(crossTab.Per);
                var what = $"Cross tab '{crossTab.Title}'";
                if (crossTab.Rows.Count is not (1 or 2)) throw new InvalidOperationException($"{what}: \"rows\" must have one or two fields, not {crossTab.Rows.Count}.");
                var splits = crossTab.Rows.Select((row, i) => ("Row" + (i + 1), row)).Append(("Column", crossTab.Column)).ToList();
                var (query, function, periods) = ViewQuery.Build(what, name, crossTab.Per, crossTab.View, crossTab.Value, splits,
                    numbersAsText: false, schema, spec.MasterView, listEntities);

                // Not the report's own title once more.
                var title = new XRLabel { Text = crossTab.Title == spec.Title ? "" : crossTab.Title, WidthF = pageWidth, HeightF = 22, TopF = 10, Font = new DXFont("Segoe UI", 11, DXFontStyle.Bold) };
                var control = new XRCrossTab { TopF = 34, DataSource = dataSource, DataMember = ViewQuery.Attach(dataSource, query, spec.MasterView, perMaster) };
                foreach (var ((column, _), period) in splits.Zip(periods))
                {
                    CrossTabGroupFieldBase field = column == "Column" ? new CrossTabColumnField() : new CrossTabRowField();
                    field.FieldName = column;
                    field.GroupInterval = period switch
                    {
                        DateTimeMeasureUnit.Month => GroupInterval.DateMonthYear,
                        DateTimeMeasureUnit.Quarter => GroupInterval.DateQuarterYear,
                        DateTimeMeasureUnit.Year => GroupInterval.DateYear,
                        _ => GroupInterval.Default,
                    };
                    if (field is CrossTabRowField row) control.RowFields.Add(row); else control.ColumnFields.Add((CrossTabColumnField)field);
                }
                control.DataFields.Add(new CrossTabDataField
                {
                    FieldName = "Value",
                    SummaryType = function switch { Aggregate.Avg => SummaryType.Average, Aggregate.Count => SummaryType.Count, _ => SummaryType.Sum },
                });
                // What does not fit goes to the next page, under the same row names.
                control.PrintOptions.PrintLayout = PrintLayout.AcrossOnly;
                control.PrintOptions.RepeatRowHeaders = control.PrintOptions.RepeatColumnHeaders = true;
                control.GenerateLayout(); // not between BeginInit and EndInit, it does nothing there
                Format(control, crossTab, function, periods);

                if (perMaster)
                {
                    ViewQuery.PlacePerMasterRow(report, "crosstab_" + number, control.DataMember, control.TopF + control.HeightF, title, control);
                }
                else
                {
                    // A band of its own: the table grows while it prints, over whatever stands below it.
                    var band = new SubBand { Name = "crosstab_" + number, HeightF = control.TopF + control.HeightF };
                    band.Controls.AddRange([title, control]);
                    ViewQuery.Footer(report, spec).SubBands.Add(band);
                }
            }
            if (number == 0) return;
            // Whole columns and rows move to the next page, not half of one.
            report.VerticalContentSplitting = VerticalContentSplitting.Smart;
            report.HorizontalContentSplitting = HorizontalContentSplitting.Smart;
        }

        private static void Format(XRCrossTab control, CrossTabSpec crossTab, Aggregate function, List<DateTimeMeasureUnit?> periods)
        {
            var rows = crossTab.Rows.Count;
            // Loading a saved layout stretches the cells to the size of the control.
            control.SizeF = new SizeF(rows * RowHeaderWidth(rows) + (control.ColumnDefinitions.Count - rows) * ValueWidth, control.RowDefinitions.Count * RowHeight);
            for (var i = 0; i < control.ColumnDefinitions.Count; i++) control.ColumnDefinitions[i].Width = i < rows ? RowHeaderWidth(rows) : ValueWidth;
            // A number that is too wide for its column widens it.
            foreach (var column in control.ColumnDefinitions.Skip(rows)) column.AutoWidthMode = DevExpress.XtraReports.UI.AutoSizeMode.GrowOnly;
            // A name that is too long for its column continues on a second line.
            foreach (var row in control.RowDefinitions) (row.Height, row.AutoHeightMode) = (RowHeight, DevExpress.XtraReports.UI.AutoSizeMode.GrowOnly);

            var format = Regex.Replace(crossTab.Format ?? "", @"^\{0:|\}$", "");
            if (format == "") format = function == Aggregate.Count ? "n0" : "n2";
            var total = string.IsNullOrWhiteSpace(crossTab.TotalLabel) ? "Total" : crossTab.TotalLabel.Trim();
            foreach (XRCrossTabCell cell in control.Cells)
            {
                // The layout is fixed: names, one row and one column of values, and totals after both.
                var isTotal = cell.DataLevel != null ? cell.RowIndex > 1 || cell.ColumnIndex > rows : cell.RowLevel == null && cell.ColumnLevel == null;
                if (cell.DataLevel != null)
                {
                    cell.TextFormatString = $"{{0:{format}}}";
                }
                else if (cell.RowIndex == 0 && cell.ColumnIndex < rows)
                {
                    var row = crossTab.Rows[cell.ColumnIndex];
                    cell.Text = string.IsNullOrWhiteSpace(row.Label) ? Regex.Replace(row.By, @"^.*[\[.]|\].*$", "") : row.Label;
                }
                else if (isTotal)
                {
                    cell.Text = total;
                }
                else if (cell.ColumnSpan > 1) // the total of one value of the first row field
                {
                    isTotal = true;
                    cell.TextFormatString = total.Replace("{", "{{").Replace("}", "}}") + " " + Pattern(periods[0]);
                }
                else
                {
                    cell.TextFormatString = Pattern(cell.RowLevel is int level ? periods[level] : periods[^1]);
                    cell.NullValueText = "(none)";
                }
                cell.Font = new DXFont("Segoe UI", 8, isTotal || cell.RowIndex == 0 ? DXFontStyle.Bold : DXFontStyle.Regular);
                cell.Padding = new PaddingInfo(3, 3, 2, 2);
                cell.TextAlignment = cell.ColumnIndex < rows ? TextAlignment.MiddleLeft : TextAlignment.MiddleRight;
                // Set for every cell: the web designer gives what is not set its own borders and colours.
                cell.BackColor = isTotal || cell.RowIndex == 0 ? Color.WhiteSmoke : Color.White;
                (cell.Borders, cell.BorderColor, cell.BorderWidth) = (BorderSide.All, Color.LightGray, 1);
            }

            static string Pattern(DateTimeMeasureUnit? period) => period == DateTimeMeasureUnit.Month ? "{0:MMM yyyy}" : "{0}";
        }

        private static float RowHeaderWidth(int rows) => rows == 1 ? 160 : 120;

        /// <summary>
        /// Whether one of the report's cross tabs is wider than the page with the data as it is now. A table that
        /// gets wider later continues on the next page, like one that does not fit on a landscape page either.
        /// </summary>
        public static bool IsTooWide(XtraReport report, ReportSpec spec, float pageWidth)
        {
            var dataSource = (SqlDataSource)report.DataSource;
            var names = spec.CrossTabs!.Select((_, i) => "CrossTab" + (i + 1)).ToArray();
            // Without a database nobody knows; landscape fits both.
            try { dataSource.Fill(names); }
            catch (Exception) { return true; }
            return names.Zip(spec.CrossTabs!).Any(pair =>
            {
                var (name, crossTab) = pair;
                var period = crossTab.Column.Period?.Trim().ToLowerInvariant();
                var columns = dataSource.Result[name].Cast<DevExpress.DataAccess.Sql.DataApi.IRow>()
                    // The columns are counted per table: one per master row, or one for all.
                    .GroupBy(row => string.IsNullOrWhiteSpace(crossTab.Per) ? null : row["Owner"], row => row["Column"] is DateTime date
                        ? period == "year" ? date.Year : period == "quarter" ? date.Year * 4 + (date.Month - 1) / 3 : date.Year * 12 + date.Month
                        : row["Column"])
                    .Select(table => table.Distinct().Count()).DefaultIfEmpty().Max();
                return crossTab.Rows.Count * RowHeaderWidth(crossTab.Rows.Count) + (columns + 1) * ValueWidth > pageWidth;
            });
        }
    }
}
