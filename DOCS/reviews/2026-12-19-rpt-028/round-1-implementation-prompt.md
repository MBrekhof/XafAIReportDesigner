REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change on branch `rpt-028-cross-tab`. Diff: `DOCS/reviews/2026-12-19-rpt-028/change.diff`. Key files, all under `XafAIReportDesigner/XafAIReportDesigner.Module/Services/`: `CrossTabBuilder.cs` (new), `ViewQuery.cs` (new; its query code was moved out of `ChartBuilder.cs`), `ChartBuilder.cs`, `ReportSpecTranslator.cs` (`CrossTabSpec`, `SplitSpec`, `SpecInstructions`, `ParseSpec`, `BuildReport`, `LayoutFingerprint`), `SchemaSqlDataSourceFactory.cs`, `SpecPipeline.cs`. Also `poc/crosstab-check.cs` (new), `poc/chart-check.cs`, `poc/prompt-check.cs`, `README.md`, `CLAUDE.md`.

Checks that pass: the solution build; `poc/crosstab-check.cs` (15 cross tabs, every cell and total read off the printed pages with its row and column name and compared with the database, before and after save and load, plus specs that must be refused); `poc/chart-check.cs`; `poc/translator-check.cs`; `poc/nesting-check.cs`; `poc/prompt-check.cs` with claude-opus-5-5 (totals 48 of 48, no cross tab where none was asked).

## The design

1. A report spec gets `crossTabs`: one Sum, Avg or Count over the rows of one view, one or two row fields, one column field; dates by month, quarter or year; always with totals. `per` = the master view: one cross tab per master row; null: one at the end of the report. The owner chose this scope; anything else goes into `omitted`.
2. Each cross tab has its own joined query (`CrossTab1`, columns Owner, Row1, Row2, Column, Value), built by `ViewQuery`, which charts use too. The DevExpress `XRCrossTab` groups and adds up. The report's filter and its one parameter apply to these queries too.
3. The owner's choice for width: when a cross tab is too wide for a portrait page with the data of the moment of generating, the whole report becomes landscape (`BuildReport` builds a portrait trial, `IsTooWide` counts the columns in the database). What still does not fit continues on the next page with the row names repeated.
4. A spec that would show wrong numbers throws `InvalidOperationException`; `SpecPipeline` then asks the model again with that reason.
5. New for charts and cross tabs: `by` may join text fields to one name (`[FirstName] + ' ' + [LastName]`).

## Earlier rounds

None for this card. Earlier findings on the code that moved to `ViewQuery`: `DOCS/reviews/2026-12-19-rpt-027/round-1-implementation-decisions.md`.

## Accepted, do not report

- Without a database at generation the report becomes landscape.
- The subtotal of rows without a date in the first row field is just "Total".
- Rows are loaded one by one, not grouped by the database. The other views are loaded whole.
- `LayoutFingerprint` does not cover page orientation, colours or fonts.
- Two products with the same name share one row, as in charts.
- Table, column and enum names come from the app's own entity classes.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Is there a spec the model can plausibly write that passes all checks and prints wrong numbers or wrong headers (rows counted twice, rows missing, the wrong owner, a total over the wrong rows)?
2. Did moving the query code into `ViewQuery` change anything for charts?
3. Can a report without cross tabs come out differently than before this change (layout, queries, fingerprint of existing reports)? `BuildReport` now drops the page per row when nothing prints per row.
4. Does `IsTooWide` count the same columns the cross tab prints, also per master row, with a filter and with a parameter?
5. Is it safe to run `BuildReport` in `Task.Run` in both hosts (WinForms and Blazor Server)?
6. Does any statement in the README, CLAUDE.md or the system prompt contradict the code or itself?
7. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
