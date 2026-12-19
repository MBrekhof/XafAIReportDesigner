#nullable enable
using System.Drawing;
using System.Text.RegularExpressions;
using DevExpress.Data.Filtering;
using DevExpress.Data.Filtering.Exceptions;
using DevExpress.DataAccess.Sql;
using DevExpress.Utils;
using DevExpress.XtraCharts;
using DevExpress.XtraReports.UI;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>
    /// Adds the charts of a <see cref="ReportSpec"/> to a report (RPT-027). Each chart gets its own query with
    /// one row per row of its view, joined up to the master row: the value is often two levels below the
    /// master (order line, order, customer), and bands or related fields lose rows there (RPT-018, RPT-023).
    /// A chart that cannot be built right throws, so the pipeline rolls again with the reason.
    /// </summary>
    internal static class ChartBuilder
    {
        private const float ChartHeight = 280;
        private const int MaxCategories = 15; // the rest becomes one "Other" bar or slice

        /// <param name="levelEntities">The report's own levels, outermost first: a chart takes the same way up to the master row.</param>
        public static void Add(XtraReport report, SchemaInfo schema, ReportSpec spec, List<string> levelEntities, float pageWidth)
        {
            var dataSource = (SqlDataSource)report.DataSource;
            var number = 0;
            foreach (var chart in spec.Charts ?? [])
            {
                var name = "Chart" + ++number;
                var perMaster = !string.IsNullOrWhiteSpace(chart.Per);
                if (perMaster && chart.Per != spec.MasterView)
                    throw Refuse(chart, $"\"per\" is '{chart.Per}', it can only be '{spec.MasterView}' or null.");

                var (query, addSeries) = Build(name, chart, schema, spec.MasterView, levelEntities);
                dataSource.Queries.Add(query);
                if (perMaster)
                    dataSource.Relations.Add(new MasterDetailInfo(spec.MasterView, name, "ID", "Owner") { Name = spec.MasterView + name });
                // Between BeginInit and EndInit the chart does not look its fields up in a data source that has read nothing yet.
                var control = new XRChart();
                control.BeginInit();
                control.DataSource = dataSource;
                control.DataMember = perMaster ? $"{spec.MasterView}.{spec.MasterView}{name}" : name;
                (control.WidthF, control.HeightF, control.TopF) = (pageWidth, ChartHeight, 10);
                addSeries(control);
                control.EndInit();

                if (perMaster)
                {
                    var band = new DetailReportBand { Name = "chart_" + number, DataSource = dataSource, DataMember = control.DataMember };
                    band.ReportPrintOptions.PrintOnEmptyDataSource = false;
                    var holder = new ReportHeaderBand { HeightF = ChartHeight + 20, KeepTogether = true };
                    holder.Controls.Add(control);
                    band.Bands.Add(holder);
                    band.Bands.Add(new DetailBand { HeightF = 0 });
                    report.Bands.Add(band);
                }
                else
                {
                    var footer = report.Bands.OfType<ReportFooterBand>().FirstOrDefault();
                    if (footer == null)
                    {
                        // On its own page when every master row has one, or it reads as part of the last row.
                        footer = new ReportFooterBand { HeightF = 0, PageBreak = spec.PagePerMasterRow ? PageBreak.BeforeBand : PageBreak.None };
                        report.Bands.Add(footer);
                    }
                    control.TopF += footer.HeightF;
                    footer.HeightF += ChartHeight + 20;
                    footer.Controls.Add(control);
                }
            }
        }

        private static (SelectQuery Query, Action<XRChart> AddSeries) Build(string name, ChartSpec chart, SchemaInfo schema, string masterView, List<string> levelEntities)
        {
            var relations = SchemaSqlDataSourceFactory.BuildRelationMap(schema);
            var columns = SchemaSqlDataSourceFactory.BuildColumnMap(schema);
            var collections = SchemaSqlDataSourceFactory.BuildCollectionRelations(schema);
            var view = columns.ContainsKey(chart.View) ? chart.View
                // Models also write the relation that lists the view.
                : relations.FirstOrDefault(r => r.Key.RelationName == chart.View).Value ?? throw Refuse(chart, $"'{chart.View}' is not a view.");
            var type = chart.Type?.Trim().ToLowerInvariant() switch
            {
                "bar" => ViewType.Bar,
                "line" => ViewType.Line,
                "pie" => ViewType.Pie,
                _ => throw Refuse(chart, $"the type '{chart.Type}' is not bar, line or pie."),
            };

            // The value: one aggregate over the view's rows.
            if (Parse(chart.Value) is not AggregateOperand { IsTopLevel: true, AggregateType: Aggregate.Sum or Aggregate.Avg or Aggregate.Count } aggregate
                || aggregate.Condition is not null)
                throw Refuse(chart, $"the value '{chart.Value}' is not a single Sum(...), Avg(...) or Count().");
            var function = aggregate.AggregateType;
            if (type == ViewType.Pie && function == Aggregate.Avg)
                throw Refuse(chart, "a pie shows the parts of a whole, which averages are not. Use a bar chart.");
            var value = function == Aggregate.Count ? "1" : Resolve(aggregate.AggregatedExpression?.ToString() ?? ""); // Count(field) does not parse
            // An order's freight, added up over its items, counts once per item; also in "item amount + freight".
            foreach (var term in Terms(Parse(value)))
            {
                var paths = FieldPathRewriter.Paths(term.ToString(), view, relations).Select(p => p.Path).ToList();
                if (paths.Count == 0 || paths.Any(p => !p.Contains('.'))) continue;
                var owner = relations[(view, paths[0].Split('.')[0])];
                throw Refuse(chart, $"'{term}' reads only fields of {owner}, which repeat for every {view} row. Leave it out, or set \"view\" to \"{owner}\".");
            }

            // What it is split by: one field, so that the database can always read it.
            var by = Resolve(chart.By);
            if (Parse(by) is not OperandProperty { PropertyName: var byPath }) throw Refuse(chart, $"\"by\" must be a single field, not '{chart.By}'.");
            var byType = TypeOf(byPath);
            var isDate = byType == typeof(DateTime) || byType == typeof(DateOnly) || byType == typeof(DateTimeOffset);
            var unit = chart.Period?.Trim().ToLowerInvariant() switch
            {
                "month" => DateTimeMeasureUnit.Month,
                "quarter" => DateTimeMeasureUnit.Quarter,
                "year" => DateTimeMeasureUnit.Year,
                null or "" => (DateTimeMeasureUnit?)null,
                _ => throw Refuse(chart, $"the period '{chart.Period}' is not month, quarter or year."),
            };
            if (isDate != unit.HasValue) throw Refuse(chart, isDate ? "\"by\" is a date, so \"period\" must be month, quarter or year." : $"\"period\" needs a date in \"by\"; '{chart.By}' is not one.");

            // Base table first, then the way up to the master row, so the master table keeps its own name: the report's filter uses it.
            var query = new SelectQuery(name);
            var tables = new Dictionary<string, Table> { [""] = query.AddTable(view) };
            var up = PathToMaster();
            Join(up, SqlJoinType.Inner);
            query.SelectColumn(tables[up], "ID", "Owner");
            var argument = ToSql(by);
            // An enum is stored as a number, which says nothing next to a bar.
            var text = byType!.IsEnum
                ? string.Concat(Enum.GetValues(byType).Cast<object>().Select(v => $"{argument} = {Convert.ToInt32(v)}, '{v}', ")) + $"ToStr({argument})"
                : $"ToStr({argument})";
            // Rows without a value for the field stay visible; rows without a date are in no period.
            query.SelectExpression(isDate ? argument : $"Iif(IsNull({argument}), '(none)', {text})", "Argument");
            query.SelectExpression(ToSql(value), "Value");

            return (query, AddSeries);

            static IEnumerable<CriteriaOperator> Terms(CriteriaOperator expression) =>
                expression is BinaryOperator { OperatorType: BinaryOperatorType.Plus or BinaryOperatorType.Minus } sum
                    ? Terms(sum.LeftOperand).Concat(Terms(sum.RightOperand)) : [expression];

            string Resolve(string expression)
            {
                var repaired = ReportSpecTranslator.RepairChains(Parse(expression).ToString(), view, relations, columns);
                foreach (var path in FieldPathRewriter.Paths(repaired, view, relations))
                {
                    if (path.IsCollection || path.InAggregate) throw Refuse(chart, $"'{expression}' has an aggregate in it.");
                    var segments = path.Path.Split('.');
                    var entity = view;
                    foreach (var segment in segments[..^1])
                    {
                        if (!relations.TryGetValue((entity, segment), out var next)) throw Refuse(chart, $"'{segment}' is not a relation of {entity}.");
                        if (collections.Contains((entity, segment))) throw Refuse(chart, $"'{segment}' leads to many rows. Set \"view\" to the view that holds the value.");
                        entity = next;
                    }
                    if (TypeOf(path.Path) == null) throw Refuse(chart, $"'{segments[^1]}' is not a readable column of {entity}.");
                }
                return repaired;
            }

            // Null for ids and unknown columns: the schema lists neither as a property.
            Type? TypeOf(string path)
            {
                var segments = path.Split('.');
                var entity = segments[..^1].Aggregate(view, (from, segment) => relations[(from, segment)]);
                var type = schema.Entities.First(e => e.TableName == entity).Properties.FirstOrDefault(p => p.ColumnName == segments[^1])?.ClrType;
                return type == null ? null : Nullable.GetUnderlyingType(type) ?? type;
            }

            string PathToMaster()
            {
                if (view == masterView)
                    return string.IsNullOrWhiteSpace(chart.Per) ? "" : throw Refuse(chart, $"a chart per {masterView} row over {masterView} rows has one row each. Set \"per\" to null or \"view\" to a view below {masterView}.");
                var level = levelEntities.IndexOf(view);
                if (level >= 0)
                {
                    var entities = levelEntities.Take(level + 1).Reverse().Append(masterView).ToList();
                    var steps = entities.Zip(entities.Skip(1)).Select(p => ReportSpecTranslator.LookupTo(p.Second, p.First, relations)).ToList();
                    if (steps.All(s => s != null)) return string.Join(".", steps);
                }
                var queue = new Queue<(string Entity, string Path)>([(view, "")]);
                var seen = new HashSet<string> { view };
                while (queue.TryDequeue(out var at))
                    foreach (var ((from, relation), target) in relations)
                    {
                        if (from != at.Entity || collections.Contains((from, relation)) || !seen.Add(target)) continue;
                        var path = at.Path == "" ? relation : at.Path + "." + relation;
                        if (target == masterView) return path;
                        queue.Enqueue((target, path));
                    }
                throw Refuse(chart, $"{view} rows do not belong to a {masterView} row. \"view\" must be {masterView} or a view below it.");
            }

            void Join(string path, SqlJoinType joinType)
            {
                var (entity, done) = (view, "");
                foreach (var relation in path.Split('.', StringSplitOptions.RemoveEmptyEntries))
                {
                    var target = relations[(entity, relation)];
                    var next = done == "" ? relation : done + "." + relation;
                    if (!tables.ContainsKey(next))
                    {
                        var used = tables.Values.Any(t => t.ActualName == target);
                        tables[next] = used ? query.AddTable(target, "t" + tables.Count) : query.AddTable(target);
                        query.AddRelation(tables[done], tables[next], joinType,
                            new RelationColumnInfo(SchemaSqlDataSourceFactory.KeyColumn(schema, entity, target), "ID"));
                    }
                    (entity, done) = (target, next);
                }
            }

            string ToSql(string expression) => FieldPathRewriter.Rewrite(Parse(expression), view, relations, p =>
            {
                var split = p.Path.LastIndexOf('.');
                var path = split < 0 ? "" : p.Path[..split];
                Join(path, SqlJoinType.LeftOuter);
                return tables[path].ActualName + "." + p.Path[(split + 1)..];
            }).ToString();

            void AddSeries(XRChart control)
            {
                var format = Regex.Replace(chart.Format ?? "", @"^\{0:|\}$", "");
                if (format == "") format = function == Aggregate.Count ? "n0" : "n2";
                var datePattern = unit switch { DateTimeMeasureUnit.Year => ":yyyy", DateTimeMeasureUnit.Quarter => ":Qq yyyy", DateTimeMeasureUnit.Month => ":MMM yyyy", _ => "" };

                if (!string.IsNullOrWhiteSpace(chart.Title))
                    control.Titles.Add(new ChartTitle { Text = chart.Title.Replace("<", "&lt;"), DXFont = new DevExpress.Drawing.DXFont("Segoe UI", 11, DevExpress.Drawing.DXFontStyle.Bold) });
                var series = new Series(string.IsNullOrWhiteSpace(chart.Title) ? name : chart.Title, type)
                {
                    ArgumentDataMember = "Argument",
                    ArgumentScaleType = isDate ? ScaleType.DateTime : ScaleType.Qualitative,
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

            CriteriaOperator Parse(string? expression)
            {
                try { return CriteriaOperator.Parse(expression) ?? throw Refuse(chart, "an expression is empty."); }
                catch (CriteriaParserException ex) { throw new InvalidOperationException($"Chart '{chart.Title}': '{expression}' does not parse.", ex); }
            }
        }

        private static InvalidOperationException Refuse(ChartSpec chart, string reason) => new($"Chart '{chart.Title}': {reason}");
    }
}
