# Session handoff, 2026-12-19

## State

RPT-025, RPT-026, RPT-027 (charts) and RPT-028 (cross tabs) are on `master`. RPT-029 (several lists per record) is on branch `rpt-029-several-lists`, reviewed by Mistral Vibe (`DOCS/reviews/2026-12-19-rpt-029/`) and not yet tested by Martin.

- **Several lists:** under each main record, below each other, each with a title, its own levels and its own totals. Code: `AddList` in `ReportSpecTranslator`. A report with one list is built exactly as before.
- **Cross tabs:** one sum, count or average, with one or two fields down the side and one across the top, with totals. Per main record, once at the end, or as the whole report. Code: `CrossTabBuilder` (Module).
- **Too wide for the page:** the whole report becomes landscape, based on the data at the moment of generating. What still does not fit continues on the next page with the row names repeated.
- **Charts** now share their query code with cross tabs: `ViewQuery` (Module). Both can split by a full name ("orders per employee").
- **Default model:** claude-opus-5-5 in both hosts (`AI:GenerateModel`). Models and keys: `AIModels` (Module).
- **Benchmark:** we keep our own pipeline. Numbers: `DOCS/RPT-020-benchmark.md`. After RPT-029 ours was right in 20 of 20 runs.

## Next

After Martin has tested RPT-029: the `DOCS/DONE.md` entry, then merge the branch into `master`. No other open work from this session. Nothing was changed in WLNCentral; that goes through its own board.

## Not tested

- Claude tested several lists only in the web app, and the request itself only through `poc/prompt-check.cs`.
- Claude tested cross tabs only in the web app. Martin tested too; which app is not recorded.
- "Fix Issues with AI" on Claude gave a suggestion, not a change to apply. gpt-5.4-mini did the same on that error.

## Watch out

- Any change to the system prompt (`SpecInstructions`) can move totals to the wrong level without a warning. Run `dotnet run poc/prompt-check.cs -- 8` and the benchmark afterwards. Both cost credit and need the `xaf-postgres` container.
- After a change in `ReportSpecTranslator`, run `dotnet run poc/translator-check.cs` and `dotnet run poc/nesting-check.cs`.
- After a change in `ViewQuery`, `ChartBuilder` or `CrossTabBuilder`, run `dotnet run poc/chart-check.cs` and `dotnet run poc/crosstab-check.cs`. They need the container, no credit.
- "0 validation issues" does not prove that a report is right.
- The designer shows sample data in a chart and field names in a cross tab. The preview shows the real data.
- In a cross tab with two row fields, the subtotal of rows without a date prints only "Total". The row itself says "(none)".
- The designer's error list shows one message (XRE021) on a product name in a table, also without charts. It is harmless.
- Reports with five or more fields per order that were made before RPT-026 still count as edited by hand, so Modify saves its result beside them.
- The test data has invoices with orders of several customers. The benchmark does not check which customer an invoice shows.
- Text such as "snabbköp" in the development database is stored with broken accents. `seed-postgres.sql` itself is fine, so the import went wrong, probably by piping the file through PowerShell.
