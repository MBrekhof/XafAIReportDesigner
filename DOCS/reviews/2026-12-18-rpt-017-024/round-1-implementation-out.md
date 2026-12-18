## Findings

- **SHOULD-FIX — [SchemaSqlDataSourceFactory.cs:180](/C:/Projects/XafAIReportDesigner/XafAIReportDesigner/XafAIReportDesigner.Module/Services/SchemaSqlDataSourceFactory.cs:180).** A field such as `Iif([ProductId] Is Null, 'No product', 'Has product')` prints status text, but the validator reports it as a raw ID because it sees the FK path. That can trigger unnecessary retries. Check whether the expression’s output is an ID before reporting it. **VERIFIED:** direct FK fields are covered by `poc/translator-check.cs`; this computed-expression case is not.

- **SHOULD-FIX — [SchemaSqlDataSourceFactory.cs:180](/C:/Projects/XafAIReportDesigner/XafAIReportDesigner/XafAIReportDesigner.Module/Services/SchemaSqlDataSourceFactory.cs:180).** An expression such as `Max([ID])` bypasses the ID warning because it is inside an aggregate, yet may print a GUID. DevExpress documents `Max(Value)` but does not confirm GUID support; **ASSUMPTION:** if `Max` accepts the GUID field here, this prints an ID without an issue. Inspect the aggregate’s result type or add a check for aggregate expressions that still return IDs. **No check exists** for this case.

- **SHOULD-FIX — [dx-benchmark.cs:147](/C:/Projects/XafAIReportDesigner/poc/dx-benchmark.cs:147).** The benchmark counts product-name matches and matches expected amounts anywhere in the exported text, without checking which product belongs to which line or whether a matched amount is in the correct row or total. For example, a report can substitute one product for another while keeping the same number of product-name matches and line amounts; the reported counts can still appear complete. Compare row-level product and amount tuples, and totals by their intended scope. **No check exists** for row association. The pipelines use the same user prompt, schema, model, and temperature, but have different instructions and retry/repair behavior, so this measures configured end-to-end pipelines rather than isolating generation quality.

## Assumptions and checks

- The plain-list detail band prints each master row once; its header repeats on each page; footer totals cover the list. **VERIFIED:** `poc/nesting-check.cs` checks row counts, headers per page, and database sum/count. DevExpress documents the no-group-fields `RepeatEveryPage` behavior and report-footer use for totals: [banded reports](https://docs.devexpress.com/XtraReports/2587).
- The ID rule covers direct `ID` and discovered FK paths. **VERIFIED:** direct table and label cases are in `poc/translator-check.cs`; computed expressions and aggregate ID results are not covered.
- Benchmark scores establish that printed rows and amounts are correct when all reported counts match. **No check exists** for row-level associations or amount placement.

No builds or tests were run. I did not open either local settings file.

BLOCKING: 0, SHOULD-FIX: 3, ACCEPTED-RISK: 0
exit code 0, 3.9 minutes, events C:\Users\marti\AppData\Local\Temp\codex-runs\round-1-implementation-out-20261218-233938.jsonl
