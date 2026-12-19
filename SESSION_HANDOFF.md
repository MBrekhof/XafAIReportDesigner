# Session handoff, 2026-12-19

## State

RPT-025 and RPT-026 are on `master`. RPT-027 (charts) is on branch `rpt-027-charts`, pushed, not merged. Reviewed by Mistral Vibe (`DOCS/reviews/2026-12-19-rpt-027/`).

- **Charts:** bar, line or pie of one sum, count or average, split by month, quarter, year or one field. Once per main record or once at the end of the report. Other requests land in the list of what was left out. Code: `ChartBuilder` (Module).
- **Default model:** claude-opus-5-5 in both hosts (`AI:GenerateModel`), because the app will run on Anthropic keys (Martin, for WLNCentral). Models and keys: `AIModels` (Module).
- **Benchmark:** we keep our own pipeline. Numbers: `DOCS/RPT-020-benchmark.md`. After RPT-027 ours was right in 20 of 20 runs.

## Next

Martin tries a chart in the WinForms designer and decides on the merge of `rpt-027-charts`. After he confirms the card, add its entry to `DOCS/DONE.md`. Nothing was changed in WLNCentral; that goes through its own board.

## Not tested

- Charts in the WinForms designer: only the start of the app was tested. Generate, save, preview and Modify with charts were tested in the web app.
- "Fix Issues with AI" on Claude gave a suggestion, not a change to apply. gpt-5.4-mini did the same on that error.

## Watch out

- Any change to the system prompt (`SpecInstructions`) can move totals to the wrong level without a warning. Run `dotnet run poc/prompt-check.cs -- 8` and the benchmark afterwards. Both cost credit and need the `xaf-postgres` container.
- After a change in `ChartBuilder`, run `dotnet run poc/chart-check.cs`. It needs the container, no credit.
- "0 validation issues" does not prove that a report is right.
- The designer shows sample data in a chart, not the report's data. The preview shows the real data.
- The designer's error list shows one message (XRE021) on a product name in a table, also without charts. It is harmless.
- Reports with five or more fields per order that were made before RPT-026 still count as edited by hand, so Modify saves its result beside them.
- The test data has invoices with orders of several customers. The benchmark does not check which customer an invoice shows.
- Text such as "snabbköp" in the development database is stored with broken accents. `seed-postgres.sql` itself is fine, so the import went wrong, probably by piping the file through PowerShell.
