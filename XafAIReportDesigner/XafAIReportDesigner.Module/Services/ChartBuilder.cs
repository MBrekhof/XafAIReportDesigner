#nullable enable
using System.Text.RegularExpressions;
using DevExpress.Data.Filtering;
using DevExpress.DataAccess.Sql;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraReports.UI;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>
    /// Adds the charts of a <see cref="ReportSpec"/> to a report (RPT-027), each over its own <see cref="ViewQuery"/>.
    /// </summary>
    internal static class ChartBuilder
    {
        private const float ChartHeight = 280;
        private const int MaxCategories = 15; // the rest becomes one "Other" bar or slice

        public static void Add(XtraReport report, SchemaInfo schema, ReportSpec spec, List<List<string>> listEntities, float pageWidth)
        {
            var dataSource = (SqlDataSource)report.DataSource;
            var number = 0;
            foreach (var chart in spec.Charts ?? [])
            {
                var name = "Chart" + ++number;
                var perMaster = !string.IsNullOrWhiteSpace(chart.Per);
                var what = $"Chart '{chart.Title}'";
                var type = chart.Type?.Trim().ToLowerInvariant() switch
                {
                    "bar" => ViewType.Bar,
                    "line" => ViewType.Line,
                    "pie" => ViewType.Pie,
                    _ => throw new InvalidOperationException($"{what}: the type '{chart.Type}' is not bar, line or pie."),
                };
                var (query, function, periods) = ViewQuery.Build(what, name, chart.Per, chart.View, chart.Value,
                    [("Argument", new SplitSpec(chart.By, chart.Period, null))], numbersAsText: true, schema, spec.MasterView, listEntities);
                if (type == ViewType.Pie && function == Aggregate.Avg)
                    throw new InvalidOperationException($"{what}: a pie shows the parts of a whole, which averages are not. Use a bar chart.");

                // Between BeginInit and EndInit the chart does not look its fields up in a data source that has read nothing yet.
                var control = new XRChart();
                control.BeginInit();
                control.DataSource = dataSource;
                control.DataMember = ViewQuery.Attach(dataSource, query, spec.MasterView, perMaster);
                (control.WidthF, control.HeightF, control.TopF) = (pageWidth, ChartHeight, 10);
                AddSeries(control, chart, name, type, function, periods[0]);
                control.EndInit();

                if (perMaster)
                {
                    ViewQuery.PlacePerMasterRow(report, "chart_" + number, control.DataMember, ChartHeight + 20, control);
                }
                else
                {
                    var footer = ViewQuery.Footer(report, spec);
                    control.TopF += footer.HeightF;
                    footer.HeightF += ChartHeight + 20;
                    footer.Controls.Add(control);
                }
            }
        }

        private static void AddSeries(XRChart control, ChartSpec chart, string name, ViewType type, Aggregate function, DateTimeMeasureUnit? unit)
        {
            var format = Regex.Replace(chart.Format ?? "", @"^\{0:|\}$", "");
            if (format == "") format = function == Aggregate.Count ? "n0" : "n2";
            var datePattern = unit switch { DateTimeMeasureUnit.Year => ":yyyy", DateTimeMeasureUnit.Quarter => ":Qq yyyy", DateTimeMeasureUnit.Month => ":MMM yyyy", _ => "" };

            if (!string.IsNullOrWhiteSpace(chart.Title))
                control.Titles.Add(new ChartTitle { Text = chart.Title.Replace("<", "&lt;"), DXFont = new DevExpress.Drawing.DXFont("Segoe UI", 11, DevExpress.Drawing.DXFontStyle.Bold) });
            var series = new Series(string.IsNullOrWhiteSpace(chart.Title) ? name : chart.Title, type)
            {
                ArgumentDataMember = "Argument",
                ArgumentScaleType = unit.HasValue ? ScaleType.DateTime : ScaleType.Qualitative,
            };
            var summary = function == Aggregate.Avg ? "AVERAGE([Value])" : "SUM([Value])";
            if (unit is DateTimeMeasureUnit measure)
            {
                series.DateTimeSummaryOptions.UseAxisMeasureUnit = false; // a pie has no axis and would get a slice per day
                series.DateTimeSummaryOptions.MeasureUnit = measure;
                series.DateTimeSummaryOptions.SummaryFunction = summary;
            }
            else
            {
                series.QualitativeSummaryOptions.SummaryFunction = summary;
                series.SeriesPointsSorting = SortingMode.Descending;
                series.SeriesPointsSortingKey = SeriesPointKey.Value_1;
                if (function != Aggregate.Avg) // "Other" adds the rest up
                {
                    series.TopNOptions.Enabled = true;
                    series.TopNOptions.Count = MaxCategories;
                    series.TopNOptions.ShowOthers = true;
                    series.TopNOptions.OthersArgument = "Other";
                }
            }
            control.Series.Add(series);

            if (type == ViewType.Pie)
            {
                series.Label.TextPattern = "{VP:p0}";
                series.LegendTextPattern = $"{{A{datePattern}}}: {{V:{format}}}";
                control.Legend.Visibility = DefaultBoolean.True;
                control.Diagram = new SimpleDiagram();
                return;
            }

            control.Legend.Visibility = DefaultBoolean.False;
            series.Label.TextPattern = $"{{V:{format}}}";
            series.Label.ResolveOverlappingMode = ResolveOverlappingMode.Default;
            series.LabelsVisibility = type == ViewType.Bar ? DefaultBoolean.True : DefaultBoolean.False;
            if (series.Label is BarSeriesLabel label) label.Position = BarSeriesLabelPosition.Top;
            var diagram = new XYDiagram();
            control.Diagram = diagram;
            diagram.AxisY.Label.TextPattern = "{V:n0}";
            if (unit is DateTimeMeasureUnit axisUnit)
            {
                diagram.AxisX.DateTimeScaleOptions.MeasureUnit = axisUnit;
                diagram.AxisX.DateTimeScaleOptions.GridAlignment = (DateTimeGridAlignment)Enum.Parse(typeof(DateTimeGridAlignment), axisUnit.ToString());
                diagram.AxisX.Label.TextPattern = $"{{A{datePattern}}}";
                // A line through January and June must not suggest revenue in March.
                if (type == ViewType.Line)
                    diagram.AxisX.DateTimeScaleOptions.ProcessMissingPoints = function == Aggregate.Avg ? ProcessMissingPointsMode.InsertEmptyPoints : ProcessMissingPointsMode.InsertZeroValues;
            }
            else if (type == ViewType.Bar)
            {
                diagram.Rotated = true; // names need the width
                diagram.AxisX.Reverse = true; // largest on top
            }
        }
    }
}
