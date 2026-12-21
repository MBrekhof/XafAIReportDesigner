using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.Data.Filtering;
using DevExpress.DataAccess.ConnectionParameters;
using DevExpress.DataAccess.Sql;
using DevExpress.XtraReports.Parameters;
using DevExpress.XtraReports.UI;
using Npgsql;

namespace XafAIReportDesigner.Module.Services
{
    /// <summary>
    /// Builds a <see cref="SqlDataSource"/> from the discovered schema: one select query
    /// per entity plus master-detail relations for every foreign key, in both directions —
    /// one-to-many (Invoices.Orders) and lookup (Orders.Customers). The AI generation
    /// path binds against exactly this member tree (see <see cref="DescribeDataMembers"/>).
    /// </summary>
    public static class SchemaSqlDataSourceFactory
    {
        public const string AppConnectionName = "XafAIReportDesigner";

        public static PostgreSqlConnectionParameters BuildConnectionParameters(string npgsqlConnectionString)
        {
            var b = new NpgsqlConnectionStringBuilder(npgsqlConnectionString);
            return new PostgreSqlConnectionParameters(b.Host, b.Port, b.Database, b.Username, b.Password);
        }

        public static string BuildSchemaText(ReflectionSchemaDiscoveryService schemaService) =>
            schemaService.GenerateDataSourceSchema() + "\n" + DescribeDataMembers(schemaService.Schema);

        /// <summary>
        /// XAF reads <c>ReportDataV2.DataTypeName</c> as a CLR type name (the business object the
        /// report is "about"). Maps the root DataMember back to the entity's CLR type, or empty.
        /// </summary>
        public static string ExtractDataTypeName(XtraReport report, SchemaInfo schema)
        {
            var root = (report.DataMember ?? "").Split('.')[0];
            var entity = schema.Entities.FirstOrDefault(e => e.TableName == root);
            return entity?.ClrType.FullName ?? "";
        }

        public static SqlDataSource Create(SchemaInfo schema, string connectionName, DataConnectionParametersBase connectionParameters)
        {
            var dataSource = new SqlDataSource(connectionParameters)
            {
                Name = "AppDataSource",
                ConnectionName = connectionName,
            };
            // Serialize the connection NAME only — embedded credentials both leak into saved
            // layouts and trip the designer's safe-loading warning on every open. The name is
            // resolved back to parameters by IConnectionProviderService (registered on the
            // designer) or RestoreAppConnection on DB load.
            dataSource.Connection.StoreConnectionNameOnly = true;

            foreach (var entity in schema.Entities)
            {
                var builder = SelectQueryFluentBuilder.AddTable(entity.TableName).SelectColumn("ID");
                foreach (var prop in entity.Properties)
                    builder = builder.SelectColumn(prop.ColumnName);
                foreach (var fk in ForeignKeys(schema).Where(f => f.OwnerTable == entity.TableName))
                    builder = builder.SelectColumn(fk.FkColumn);
                dataSource.Queries.Add(builder.Build(entity.TableName));
            }

            foreach (var fk in ForeignKeys(schema))
            {
                // Self-referencing FKs (Employee.ReportsTo) would produce two relations
                // with the same auto-name — skip them, hierarchies are out of scope here.
                if (fk.OwnerTable == fk.TargetTable) continue;

                // One-to-many: each target row exposes its owner rows (relation "InvoicesOrders").
                dataSource.Relations.Add(new MasterDetailInfo(fk.TargetTable, fk.OwnerTable, "ID", fk.FkColumn)
                    { Name = fk.CollectionRelation });
                // Lookup: each owner row exposes its target row (relation "OrdersCustomers").
                dataSource.Relations.Add(new MasterDetailInfo(fk.OwnerTable, fk.TargetTable, fk.FkColumn, "ID")
                    { Name = fk.LookupRelation });
            }

            return dataSource;
        }

        /// <summary>Removes the queries and relations of the views a report does not read.</summary>
        public static void KeepOnly(SqlDataSource dataSource, ISet<string> views)
        {
            foreach (var relation in dataSource.Relations.Where(r => !views.Contains(r.MasterQueryName) || !views.Contains(r.DetailQueryName)).ToList())
                dataSource.Relations.Remove(relation);
            foreach (var query in dataSource.Queries.Where(q => !views.Contains(q.Name)).ToList())
                dataSource.Queries.Remove(query);
        }

        /// <summary>The query behind the report's own rows; null for a report without our kind of data source.</summary>
        public static SelectQuery MasterQuery(XtraReport report) =>
            (report.DataSource as SqlDataSource)?.Queries.FirstOrDefault(q => q.Name == report.DataMember) as SelectQuery;

        /// <summary>
        /// Puts the spec's filter and parameter in the master query, so the database selects the rows.
        /// ponytail: the other views are still loaded whole. Fine for this database; WLNCentral's copy
        /// joins every query back to the filtered master, port that when a view gets too big to load.
        /// </summary>
        public static void SelectMasterRows(XtraReport report, SchemaInfo schema, string filter, ParameterSpec parameter)
        {
            if (filter == null && parameter == null) return;
            var view = report.DataMember;
            var query = MasterQuery(report) ?? throw new InvalidOperationException($"'{view}' is not a view of the schema.");
            var relations = BuildRelationMap(schema);
            CriteriaOperator condition = null;
            if (filter != null)
            {
                // A select query names its columns [View.Column]; the spec writes them bare, or sometimes like that.
                try { condition = CriteriaOperator.Parse(filter); }
                catch (DevExpress.Data.Filtering.Exceptions.CriteriaParserException ex)
                { throw new InvalidOperationException($"The filter does not parse: {filter}", ex); }
                condition = FieldPathRewriter.Rewrite(condition, view, relations,
                    p => p.Path.StartsWith(view + ".") ? p.Path : view + "." + p.Path);
            }
            // A chart or cross tab reads its own rows, joined to the same master table: the same condition selects them (RPT-027).
            var queries = ((SqlDataSource)report.DataSource).Queries.OfType<SelectQuery>()
                .Where(q => q == query || schema.Entities.All(e => e.TableName != q.Name)).ToList();
            if (parameter == null) { foreach (var q in queries) q.FilterString = condition.ToString(); return; }

            var name = parameter.Column.Split('.')[^1].Trim('[', ']', ' ');
            var column = schema.Entities.First(e => e.TableName == view).Properties
                .FirstOrDefault(p => p.ColumnName.Equals(name, StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidOperationException($"Parameter: '{parameter.Column}' is not a column of {view}.");
            var type = Nullable.GetUnderlyingType(column.ClrType) ?? column.ClrType;
            if (type.IsEnum) type = typeof(int); // stored as a number; the pick list shows the number too

            var field = new OperandProperty(view + "." + column.ColumnName);
            var parameterName = "p" + column.ColumnName;
            foreach (var q in queries)
            {
                q.Parameters.Add(new QueryParameter(parameterName, typeof(DevExpress.DataAccess.Expression),
                    new DevExpress.DataAccess.Expression("?" + parameterName, type)));
                q.FilterString = CriteriaOperator.And(condition, new BinaryOperator(field, new OperandParameter(parameterName), BinaryOperatorType.Equal)).ToString();
            }

            // The pick list: the values the filter leaves, without the parameter itself.
            var choices = SelectQueryFluentBuilder.AddTable(view).SelectColumn(column.ColumnName).SortBy(column.ColumnName).Build(view + "Choices");
            choices.Distinct = true;
            choices.FilterString = CriteriaOperator.And(condition, new NotOperator(new NullOperator(field))).ToString();
            var dataSource = (SqlDataSource)report.DataSource;
            dataSource.Queries.Add(choices);
            report.Parameters.Add(new Parameter
            {
                Name = parameterName,
                Description = string.IsNullOrWhiteSpace(parameter.Label) ? column.ColumnName : parameter.Label,
                Type = type,
                ValueSourceSettings = new DynamicListLookUpSettings
                {
                    DataSource = dataSource, DataMember = choices.Name, ValueMember = column.ColumnName, DisplayMember = column.ColumnName,
                },
            });
        }

        /// <summary>
        /// Expression rules + the relation list for the data source built by <see cref="Create"/>,
        /// appended to the AI schema so spec expressions match by construction. Band layout is
        /// the translator's business, not the model's — no band rules here (RPT-014).
        /// </summary>
        public static string DescribeDataMembers(SchemaInfo schema)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Expression rules for the attached data source (follow these exactly):");
            sb.AppendLine("- Reach related rows through relation names: [OrdersCustomers].[CompanyName] returns the order's customer name.");
            sb.AppendLine("- Expressions are relative to the row they are evaluated on: a masterFields expression sees the master view's columns, a level's columns/headerFields see that level's entity columns. Do not prefix with the path from the master view.");
            sb.AppendLine("- Use ONLY the columns listed above — do not invent fields (no [Description], no [VatRate]). Constants such as a VAT rate are numeric literals in the expression.");
            sb.AppendLine();
            sb.AppendLine("Relations available (RelationName: meaning):");
            foreach (var fk in ForeignKeys(schema).Where(f => f.OwnerTable != f.TargetTable))
            {
                var via = fk.LookupRelation != fk.OwnerTable + fk.TargetTable ? $" via {fk.FkColumn}" : "";
                sb.AppendLine($"- {fk.CollectionRelation}: from a {fk.TargetTable} row to its {fk.OwnerTable} rows{via} (one-to-many)");
                sb.AppendLine($"- {fk.LookupRelation}: from an {fk.OwnerTable} row to its single {fk.TargetTable} row{via} (lookup)");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Validates every expression binding and DetailReportBand path in a generated
        /// report against the schema + relation graph. Returns human-readable issues —
        /// exactly the failures generation varies on (unresolvable field paths, empty []
        /// operands, wrong relation names, malformed syntax). SpecPipeline rolls again on a
        /// non-empty result and keeps the best roll — never a repair request against the
        /// existing report (see CLAUDE.md: repair-style requests mutate and regenerate broadly).
        /// </summary>
        public static IReadOnlyList<string> ValidateBindings(XtraReport report, SchemaInfo schema)
        {
            var issues = new List<string>();
            var relations = BuildRelationMap(schema);
            var columns = BuildColumnMap(schema);
            var collections = BuildCollectionRelations(schema);
            var foreignKeys = ForeignKeys(schema).Select(f => (f.OwnerTable, f.FkColumn)).ToHashSet();
            // The queries behind charts and cross tabs are not in the schema (RPT-027, RPT-028).
            foreach (var chart in (report.DataSource as SqlDataSource)?.Relations.Where(r => !columns.ContainsKey(r.DetailQueryName)).ToList() ?? [])
            {
                relations[(chart.MasterQueryName, chart.Name)] = chart.DetailQueryName;
                columns[chart.DetailQueryName] = ["Owner", "Argument", "Row1", "Row2", "Column", "Value"];
            }

            ValidateBands(report.Bands, ResolveContext(report.DataMember, relations, columns, issues, "report"));
            if (MasterQuery(report)?.FilterString is { Length: > 0 } filter)
                FieldPathRewriter.Rewrite(filter, report.DataMember, relations, p =>
                {
                    // [View.Column] and nothing else: this becomes the WHERE of one table.
                    var name = p.Path.StartsWith(report.DataMember + ".") ? p.Path[(report.DataMember.Length + 1)..] : p.Path;
                    if (p.InAggregate || p.IsCollection || !columns[report.DataMember].Contains(name))
                        issues.Add($"filter: [{name}] is not a column of {report.DataMember} — a filter can only use the master view's own columns.");
                    return p.Path;
                });
            return issues;

            void ValidateBands(BandCollection bands, string contextEntity)
            {
                foreach (Band band in bands)
                {
                    var bandContext = contextEntity;
                    if (band is DetailReportBand detailReport)
                        bandContext = ResolveContext(detailReport.DataMember, relations, columns, issues, $"band '{band.Name}'");

                    foreach (var binding in band.ExpressionBindings.Cast<ExpressionBinding>())
                        ValidateExpression(binding.Expression, band.Name, band.Name, bandContext, inTable: false);
                    ValidateControls(band, band, bandContext);

                    // Totals sit in the footer of the band below the row they are for. Models write such
                    // a total for an order that prints nothing while they mean the whole invoice.
                    if (band is DetailReportBand { Parent: DetailReportBand owner } &&
                        ((DetailReportBand)band).Bands.OfType<GroupFooterBand>().Any(f => f.Controls.Count > 0) &&
                        owner.Bands.OfType<DetailBand>().All(d => d.Controls.Count == 0))
                        issues.Add($"The totals per {owner.DataMember.Split('.')[^1]} row have nothing above them that says which row they are for: " +
                            $"for totals per {report.DataMember} row set \"per\" to \"{report.DataMember}\", otherwise give that level headerFields.");
                    if (band is DetailReportBand nested)
                        ValidateBands(nested.Bands, bandContext);
                }
            }

            void ValidateControls(XRControl control, Band band, string contextEntity)
            {
                foreach (XRControl child in control.Controls)
                {
                    // Nested bands surface in Controls too — the band walk validates them
                    // with their own data context.
                    if (child is Band) continue;
                    foreach (var binding in child.ExpressionBindings.Cast<ExpressionBinding>())
                        ValidateExpression(binding.Expression, child.Name, band.Name, contextEntity, inTable: child is XRTableCell);
                    ValidateControls(child, band, contextEntity);
                }
            }

            void ValidateExpression(string expression, string controlName, string bandName, string contextEntity, bool inTable)
            {
                if (contextEntity == null) return;
                if (string.IsNullOrWhiteSpace(expression))
                {
                    issues.Add($"Control '{controlName}' (band '{bandName}'): expression is empty — bind it to a real field.");
                    return;
                }
                // Syntax gate: the report evaluates expressions with the criteria-language parser,
                // so a chain walk alone would pass "[Quantity] +" with zero issues (RPT-013).
                CriteriaOperator parsed;
                try { parsed = CriteriaOperator.Parse(expression); }
                catch (DevExpress.Data.Filtering.Exceptions.CriteriaParserException ex)
                {
                    issues.Add($"Control '{controlName}' (band '{bandName}'): expression does not parse — {ex.Message}");
                    return;
                }

                FieldPathRewriter.Rewrite(parsed, contextEntity, relations, path =>
                {
                    if (PathIssue(path, inTable) is string issue)
                        issues.Add($"Control '{controlName}' (band '{bandName}'): [{path.Path.Replace(".", "].[")}] {issue}");
                    return path.Path;
                });
            }

            string PathIssue(FieldPath path, bool inTable)
            {
                var entity = path.Entity;
                var segments = path.Path.Split('.');
                if (segments.Contains("")) return "is an empty operand — bind it to a real field.";
                var losesRows = false;
                for (int i = 0; i < segments.Length; i++)
                {
                    if (relations.TryGetValue((entity, segments[i]), out var next))
                    {
                        // DevExpress reads only the FIRST row behind a one-to-many step, except the last
                        // step of an aggregate's own path: [OrdersOrderItems].Count() sees every item,
                        // [OrdersOrderItems.OrderItemsProducts].Count() is always 1 (RPT-023).
                        losesRows |= collections.Contains((entity, segments[i])) && !(path.IsCollection && i == segments.Length - 1);
                        entity = next;
                        continue;
                    }
                    if (i < segments.Length - 1 || path.IsCollection || !columns[entity].Contains(segments[i]))
                        return $"does not resolve — '{segments[i]}' is not a column or relation of \"{entity}\".";
                }
                // ponytail: not reported for single labels. An invoice has no customer of its own, and
                // [InvoicesOrders].[OrdersCustomers].[CompanyName] is the sensible way to show one.
                if (losesRows && (inTable || path.InAggregate || path.IsCollection))
                    return "goes through a one-to-many relation and reads only the first related row — it needs its own level.";
                // Testing an id is fine; printing one, also as Max([ID]), shows a GUID where the reader expects a name (RPT-024).
                return !path.Compared && !path.IsCollection && (segments[^1] == "ID" || foreignKeys.Contains((entity, segments[^1])))
                    ? "prints a raw id — use a readable column of the related view."
                    : null;
            }
        }

        private static string ResolveContext(string dataMember, Dictionary<(string, string), string> relations,
            Dictionary<string, HashSet<string>> columns, List<string> issues, string owner)
        {
            if (string.IsNullOrEmpty(dataMember))
            {
                // The root report needs a master view; a DetailReportBand without a member
                // simply inherits its parent's context.
                if (owner == "report") issues.Add("report: DataMember is empty — the report iterates nothing.");
                return null;
            }
            var segments = dataMember.Split('.');
            if (!columns.ContainsKey(segments[0]))
            {
                issues.Add($"{owner}: DataMember '{dataMember}' does not start with a known view.");
                return null;
            }
            var entity = segments[0];
            foreach (var segment in segments.Skip(1))
            {
                if (!relations.TryGetValue((entity, segment), out entity))
                {
                    issues.Add($"{owner}: DataMember '{dataMember}' — '{segment}' is not a relation of the preceding view.");
                    return null;
                }
            }
            return entity;
        }

        public static Dictionary<(string Master, string RelationName), string> BuildRelationMap(SchemaInfo schema)
        {
            var map = new Dictionary<(string, string), string>();
            foreach (var fk in ForeignKeys(schema).Where(f => f.OwnerTable != f.TargetTable))
            {
                map[(fk.TargetTable, fk.CollectionRelation)] = fk.OwnerTable;
                map[(fk.OwnerTable, fk.LookupRelation)] = fk.TargetTable;
            }
            return map;
        }

        /// <summary>The relations of <see cref="BuildRelationMap"/> that lead to many rows, not to a single one.</summary>
        public static HashSet<(string Master, string RelationName)> BuildCollectionRelations(SchemaInfo schema) =>
            ForeignKeys(schema).Where(f => f.OwnerTable != f.TargetTable)
                .Select(f => (f.TargetTable, f.CollectionRelation)).ToHashSet();

        public static Dictionary<string, HashSet<string>> BuildColumnMap(SchemaInfo schema)
        {
            var map = new Dictionary<string, HashSet<string>>();
            foreach (var entity in schema.Entities)
            {
                var cols = new HashSet<string>(StringComparer.Ordinal) { "ID" };
                foreach (var prop in entity.Properties) cols.Add(prop.ColumnName);
                foreach (var fk in ForeignKeys(schema).Where(f => f.OwnerTable == entity.TableName)) cols.Add(fk.FkColumn);
                map[entity.TableName] = cols;
            }
            return map;
        }

        /// <summary>The column of <paramref name="owner"/> that holds the ID of its <paramref name="target"/> row.</summary>
        public static string KeyColumn(SchemaInfo schema, string owner, string target) =>
            ForeignKeys(schema).Last(f => f.OwnerTable == owner && f.TargetTable == target).FkColumn;

        /// <summary>The FK column of <paramref name="owner"/> for a specific lookup <paramref name="relationName"/>.</summary>
        public static string KeyColumnForRelation(SchemaInfo schema, string owner, string relationName) =>
            ForeignKeys(schema).First(f => f.OwnerTable == owner && f.LookupRelation == relationName).FkColumn;

        private static IEnumerable<(string OwnerTable, string FkColumn, string TargetTable, string LookupRelation, string CollectionRelation)> ForeignKeys(SchemaInfo schema)
        {
            var raw = new List<(string OwnerTable, string PropertyName, string FkColumn, string TargetTable)>();
            foreach (var entity in schema.Entities)
            {
                foreach (var rel in entity.Relationships.Where(r => !r.IsCollection))
                {
                    if (entity.ClrType == null || entity.ClrType.GetProperty(rel.PropertyName + "Id") != null)
                    {
                        var target = schema.FindEntity(rel.TargetEntity)?.TableName ?? rel.TargetEntity;
                        raw.Add((entity.TableName, rel.PropertyName, rel.PropertyName + "Id", target));
                    }
                }
            }

            // Disambiguate only when an entity has multiple FKs to the same target table,
            // preserving existing relation names for all single-FK pairs.
            var pairCounts = raw.GroupBy(f => (f.OwnerTable, f.TargetTable))
                .ToDictionary(g => g.Key, g => g.Count());
            foreach (var fk in raw)
            {
                var multi = pairCounts[(fk.OwnerTable, fk.TargetTable)] > 1;
                var lookup = multi ? fk.OwnerTable + fk.PropertyName : fk.OwnerTable + fk.TargetTable;
                var collection = multi ? fk.TargetTable + fk.OwnerTable + fk.PropertyName : fk.TargetTable + fk.OwnerTable;
                yield return (fk.OwnerTable, fk.FkColumn, fk.TargetTable, lookup, collection);
            }
        }
    }
}
