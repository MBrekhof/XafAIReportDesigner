REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-027-charts`. Diff: `DOCS/reviews/2026-12-19-rpt-027/change.diff`. Key files, all under `XafAIReportDesigner/XafAIReportDesigner.Module/Services/`: `ChartBuilder.cs` (new), `ReportSpecTranslator.cs` (`ChartSpec`, `SpecInstructions`, `ParseSpec`, `BuildReport`, `LayoutFingerprint`), `SchemaSqlDataSourceFactory.cs` (`SelectMasterRows`, `ValidateBindings`, `KeyColumn`). Also `poc/chart-check.cs` (new), `poc/prompt-check.cs`, `README.md`, `CLAUDE.md`, `DOCS/DONE.md`.

Checks that pass: the solution build; `poc/chart-check.cs` (14 charts, every drawn point compared with the database, before and after save and load, plus 10 specs that must be refused); `poc/translator-check.cs`; `poc/nesting-check.cs`; `poc/prompt-check.cs` with claude-opus-5-5 (totals 48 of 48, charts 24 of 24, unsupported charts listed in 8 of 8); the benchmark (20 of 20 right); Modify with charts (20 of 20); in the web app: Generate, open, save, preview and Modify of a report with two charts.

## The design

1. A report spec gets `charts`: bar, line or pie, one Sum, Avg or Count over the rows of one view, split by one field; dates by month, quarter or year. `per` = the master view: one chart per master row; null: one at the end of the report. The owner chose this scope; anything else goes into `omitted`.
2. Each chart has its own joined query (`Chart1`, columns Owner, Argument, Value), from its view up to the master table. The chart control summarises the rows. The report's filter and its one parameter apply to the chart queries too.
3. A spec that would draw a wrong or empty chart throws `InvalidOperationException`; `SpecPipeline` then asks the model again with that reason.
4. Categories are sorted by value; above 15 the rest becomes "Other", except for averages. Rows without a value for the field are shown as "(none)"; rows without a date are left out.

## Earlier rounds

None for this card.

## Accepted, do not report

- A chart moves to the next page when it does not fit.
- `LayoutFingerprint` covers a chart's data and type, not its colours or axis settings.
- Chart rows are loaded one by one, not grouped by the database (small data, and the control does it right).
- Table, column and enum names come from the app's own entity classes.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Is there a spec the model can plausibly write that passes all checks and draws wrong numbers (rows counted twice, rows missing, the wrong owner)?
2. Can the way up to the master row (`PathToMaster`) differ from what the report's own levels print?
3. Do the filter and the parameter reach every chart query, with column names that stay unambiguous when the master table is joined?
4. Can a report without charts come out differently than before this change (layout, queries, fingerprint of existing reports)?
5. Can `ValidateBindings` now miss an issue it reported before?
6. Does any statement in the README, CLAUDE.md or the system prompt contradict the code or itself?
7. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
