#nullable enable
using DevExpress.Data.Filtering;
using DevExpress.Data.Filtering.Exceptions;
using DevExpress.DataAccess.Sql;
using DevExpress.XtraCharts;
using DevExpress.XtraReports.UI;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>
    /// What charts (RPT-027) and cross tabs (RPT-028) share. Each gets its own query with one row per row of
    /// its view, joined up to the master row: the value is often two levels below the master (order line,
    /// order, customer), and bands or related fields lose rows there (RPT-018, RPT-023). What cannot be
    /// built right throws, so the pipeline rolls again with the reason.
    /// </summary>
    internal static class ViewQuery
    {
        /// <param name="what">What the query is for, as it is named in a refusal.</param>
        /// <param name="splits">The fields the value is split by, each with the name of its column in the query.</param>
        /// <param name="numbersAsText">Numbers become text like the other fields, with "(none)" for a missing one. False keeps them in number order.</param>
        /// <param name="listEntities">The levels of each of the report's lists, outermost first: the query takes the same way up to the master row.</param>
        public static (SelectQuery Query, Aggregate Function, List<DateTimeMeasureUnit?> Periods) Build(string what, string name, string? per,
            string viewName, string valueExpression, List<(string Column, SplitSpec Split)> splits, bool numbersAsText,
            SchemaInfo schema, string masterView, List<List<string>> listEntities)
        {
            var perMaster = !string.IsNullOrWhiteSpace(per);
            if (perMaster && per != masterView) throw Refuse($"\"per\" is '{per}', it can only be '{masterView}' or null.");
            var relations = SchemaSqlDataSourceFactory.BuildRelationMap(schema);
            var columns = SchemaSqlDataSourceFactory.BuildColumnMap(schema);
            var collections = SchemaSqlDataSourceFactory.BuildCollectionRelations(schema);
            var view = columns.ContainsKey(viewName) ? viewName
                // Models also write the relation that lists the view.
                : relations.FirstOrDefault(r => r.Key.RelationName == viewName).Value ?? throw Refuse($"'{viewName}' is not a view.");

            // The value: one aggregate over the view's rows.
            if (Parse(valueExpression) is not AggregateOperand { IsTopLevel: true, AggregateType: Aggregate.Sum or Aggregate.Avg or Aggregate.Count } aggregate
                || aggregate.Condition is not null)
                throw Refuse($"the value '{valueExpression}' is not a single Sum(...), Avg(...) or Count().");
            var function = aggregate.AggregateType;
            var value = function == Aggregate.Count ? "1" : Resolve(aggregate.AggregatedExpression?.ToString() ?? ""); // Count(field) does not parse
            // An order's freight, added up over its items, counts once per item; also in "item amount + freight".
            foreach (var term in Terms(Parse(value)))
            {
                var paths = FieldPathRewriter.Paths(term.ToString(), view, relations).Select(p => p.Path).ToList();
                if (paths.Count == 0 || paths.Any(p => !p.Contains('.'))) continue;
                var owner = relations[(view, paths[0].Split('.')[0])];
                throw Refuse($"'{term}' reads only fields of {owner}, which repeat for every {view} row. Leave it out, or set \"view\" to \"{owner}\".");
            }

            // Base table first, then the way up to the master row, so the master table keeps its own name: the report's filter uses it.
            var query = new SelectQuery(name);
            var tables = new Dictionary<string, Table> { [""] = query.AddTable(view) };
            var up = PathToMaster();
            Join(up, SqlJoinType.Inner);
            query.SelectColumn(tables[up], "ID", "Owner");
            var periods = new List<DateTimeMeasureUnit?>();
            foreach (var (column, split) in splits) periods.Add(AddSplit(column, split));
            query.SelectExpression(ToSql(value), "Value");

            return (query, function, periods);

            // One field, or text fields joined to one name, so that the database can always read it.
            DateTimeMeasureUnit? AddSplit(string column, SplitSpec split)
            {
                var by = Resolve(split.By);
                var parts = NameParts(Parse(by)).ToList();
                if (parts.OfType<OperandProperty>().FirstOrDefault() is not { PropertyName: var byPath }
                    || parts.Count > 1 && !parts.All(p => p is OperandProperty field ? TypeOf(field.PropertyName) == typeof(string) : p is OperandValue { Value: string }))
                    throw Refuse($"\"by\" must be a single field, or text fields joined with +, not '{split.By}'.");
                var byType = TypeOf(byPath)!;
                var isDate = byType == typeof(DateTime) || byType == typeof(DateOnly) || byType == typeof(DateTimeOffset);
                var unit = split.Period?.Trim().ToLowerInvariant() switch
                {
                    "month" => DateTimeMeasureUnit.Month,
                    "quarter" => DateTimeMeasureUnit.Quarter,
                    "year" => DateTimeMeasureUnit.Year,
                    null or "" => (DateTimeMeasureUnit?)null,
                    _ => throw Refuse($"the period '{split.Period}' is not month, quarter or year."),
                };
                if (isDate != unit.HasValue) throw Refuse(isDate ? $"'{split.By}' is a date, so its \"period\" must be month, quarter or year." : $"\"period\" needs a date in \"by\"; '{split.By}' is not one.");

                if (parts.Count > 1)
                {
                    // A missing part is left out of the name; only without any part there is none.
                    var fields = parts.OfType<OperandProperty>().Select(p => ToSql(p.ToString())).ToList();
                    var name = string.Join(", ", parts.Select(p => p is OperandProperty ? $"IsNull({ToSql(p.ToString())}, '')" : p.ToString()));
                    query.SelectExpression($"Iif({string.Join(" And ", fields.Select(f => $"IsNull({f})"))}, '(none)', Concat({name}))", column);
                    return null;
                }

                var argument = ToSql(by);
                // An enum is stored as a number, which says nothing to a reader.
                var text = byType.IsEnum
                    ? string.Concat(Enum.GetValues(byType).Cast<object>().Select(v => $"{argument} = {Convert.ToInt32(v)}, '{v}', ")) + $"ToStr({argument})"
                    : $"ToStr({argument})";
                var isNumber = !byType.IsEnum && (byType == typeof(decimal) || byType.IsPrimitive && byType != typeof(bool));
                // Rows without a value for the field stay visible.
                query.SelectExpression(isDate || isNumber && !numbersAsText ? argument : $"Iif(IsNull({argument}), '(none)', {text})", column);
                return unit;
            }

            static IEnumerable<CriteriaOperator> NameParts(CriteriaOperator expression) => expression switch
            {
                BinaryOperator { OperatorType: BinaryOperatorType.Plus } sum => NameParts(sum.LeftOperand).Concat(NameParts(sum.RightOperand)),
                FunctionOperator { OperatorType: FunctionOperatorType.Concat } concat => concat.Operands.SelectMany(NameParts),
                _ => [expression],
            };

            static IEnumerable<CriteriaOperator> Terms(CriteriaOperator expression) =>
                expression is BinaryOperator { OperatorType: BinaryOperatorType.Plus or BinaryOperatorType.Minus } sum
                    ? Terms(sum.LeftOperand).Concat(Terms(sum.RightOperand)) : [expression];

            string Resolve(string expression)
            {
                var repaired = ReportSpecTranslator.RepairChains(Parse(expression).ToString(), view, relations, columns);
                foreach (var path in FieldPathRewriter.Paths(repaired, view, relations))
                {
                    if (path.IsCollection || path.InAggregate) throw Refuse($"'{expression}' has an aggregate in it.");
                    var segments = path.Path.Split('.');
                    var entity = view;
                    foreach (var segment in segments[..^1])
                    {
                        if (!relations.TryGetValue((entity, segment), out var next)) throw Refuse($"'{segment}' is not a relation of {entity}.");
                        if (collections.Contains((entity, segment))) throw Refuse($"'{segment}' leads to many rows. Set \"view\" to the view that holds the value.");
                        entity = next;
                    }
                    if (TypeOf(path.Path) == null) throw Refuse($"'{segments[^1]}' is not a readable column of {entity}.");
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
                    return !perMaster ? "" : throw Refuse($"one per {masterView} row over {masterView} rows has one row each. Set \"per\" to null or \"view\" to a view below {masterView}.");
                if (listEntities.FirstOrDefault(l => l.Contains(view)) is { } levels)
                {
                    var entities = levels.Take(levels.IndexOf(view) + 1).Reverse().Append(masterView).ToList();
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
                throw Refuse($"{view} rows do not belong to a {masterView} row. \"view\" must be {masterView} or a view below it.");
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
                            new RelationColumnInfo(SchemaSqlDataSourceFactory.KeyColumnForRelation(schema, entity, relation), "ID"));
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

            CriteriaOperator Parse(string? expression)
            {
                try { return CriteriaOperator.Parse(expression) ?? throw Refuse("an expression is empty."); }
                catch (CriteriaParserException ex) { throw new InvalidOperationException($"{what}: '{expression}' does not parse.", ex); }
            }

            InvalidOperationException Refuse(string reason) => new($"{what}: {reason}");
        }

        /// <summary>Adds the query to the report's data source; returns the data member that reads it, per master row or whole.</summary>
        public static string Attach(SqlDataSource dataSource, SelectQuery query, string masterView, bool perMaster)
        {
            dataSource.Queries.Add(query);
            if (!perMaster) return query.Name;
            dataSource.Relations.Add(new MasterDetailInfo(masterView, query.Name, "ID", "Owner") { Name = masterView + query.Name });
            return $"{masterView}.{masterView}{query.Name}";
        }

        /// <summary>A band that prints the controls once per master row, and nothing for a master row without data.</summary>
        public static void PlacePerMasterRow(XtraReport report, string bandName, string dataMember, float height, params XRControl[] controls)
        {
            var band = new DetailReportBand { Name = bandName, DataSource = report.DataSource, DataMember = dataMember };
            band.ReportPrintOptions.PrintOnEmptyDataSource = false;
            var holder = new ReportHeaderBand { HeightF = height, KeepTogether = true };
            holder.Controls.AddRange(controls);
            band.Bands.Add(holder);
            band.Bands.Add(new DetailBand { HeightF = 0 });
            report.Bands.Add(band);
        }

        /// <summary>The band at the end of the report, below the totals when there are any.</summary>
        public static ReportFooterBand Footer(XtraReport report, ReportSpec spec)
        {
            var footer = report.Bands.OfType<ReportFooterBand>().FirstOrDefault();
            if (footer != null) return footer;
            // On its own page when every master row has one, or it reads as part of the last row.
            footer = new ReportFooterBand { HeightF = 0, PageBreak = spec.PagePerMasterRow ? PageBreak.BeforeBand : PageBreak.None };
            report.Bands.Add(footer);
            return footer;
        }
    }
}
