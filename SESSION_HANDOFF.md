# Session handoff, 2026-12-23

## State

RPT-032 (Google, as an extra choice next to Claude and Mistral) is on `master`. Numbers: `DOCS/RPT-020-benchmark.md`. Review: `DOCS/reviews/2026-12-23-rpt-032/`.

- **gemini-helium** is the only Google model in the dropdown. It scored as high as claude-opus-5-5.
- **"Fix Issues with AI" does not work on Gemini.** It runs on Claude or OpenAI if there is a key, otherwise it is off.
- Merged with it: older work without a card. What users notice: leaving the web page during a run cancels it and drops the result (Martin agreed on 2026-12-23), and the AI buttons are disabled during a run. A CI workflow is there too; it does nothing until the secret `DEVEXPRESS_NUGET_FEED` is set.

RPT-030 (is Mistral good enough?) is measured and on `master`. All three models reached the score of claude-opus-5-5; mistral-5-flash is the best choice. Numbers: `README.md` and `DOCS/RPT-020-benchmark.md`.

RPT-031 (Mistral in both hosts) is on `master`. With a Mistral key both apps offer mistral-5-flash. With it as default model, "Fix Issues with AI" runs on it too. Tested with only a Mistral key: Generate and Modify in both apps, "Fix Issues with AI" in the web app.

RPT-025, RPT-026, RPT-027 (charts), RPT-028 (cross tabs) and RPT-029 (several lists per record) are on `master`. Martin tested RPT-029; Mistral Vibe reviewed it (`DOCS/reviews/2026-12-19-rpt-029/`).

- **Several lists:** under each main record, below each other, each with a title, its own levels and its own totals. Code: `AddList` in `ReportSpecTranslator`. A report with one list is built exactly as before.
- **Cross tabs:** one sum, count or average, with one or two fields down the side and one across the top, with totals. Per main record, once at the end, or as the whole report. Code: `CrossTabBuilder` (Module).
- **Too wide for the page:** the whole report becomes landscape, based on the data at the moment of generating. What still does not fit continues on the next page with the row names repeated.
- **Charts** now share their query code with cross tabs: `ViewQuery` (Module). Both can split by a full name ("orders per employee").
- **Default model:** claude-opus-5-5 in both hosts (`AI:GenerateModel`). Models and keys: `AIModels` (Module).
- **Benchmark:** we keep our own pipeline. Numbers: `DOCS/RPT-020-benchmark.md`. After RPT-029 ours was right in 20 of 20 runs.

## Next

No card is in progress. RPT-032 is in Review until Martin confirms it; then it gets its entry in `DOCS/DONE.md`.

Nothing was changed in WLNCentral; that goes through its own board.

## Not tested

- The CI workflow has never built anything: the secret is not set.
- In the WinForms app with only a Google key: that the "Fix Issues with AI" button is gone. Generate and Modify work there.
- On Mistral: "Fix Issues with AI" in the WinForms app, and lower reasoning settings.
- Claude tested several lists only in the web app. Martin tested too; which app is not recorded.
- Claude tested cross tabs only in the web app. Martin tested too; which app is not recorded.

## Watch out

- Mistral Vibe's included usage is used up until 2027-01-01. Until then only the Anthropic subagent can review.
- Google retires models quickly: gemini-2.5-flash and -pro stopped on 2026-12-01. Check that a model exists before offering it.
- "Fix Issues with AI" gives advice without a change to apply when an error has no simple repair, for example a misspelled relation. Claude and Mistral both do that; a misspelled field they repair.
- Mistral: always `api.eu.mistral.ai`. The standard address does not promise processing in the EU.
- `poc/set-anthropic-key.ps1` is now `poc/set-api-key.ps1`, with `Mistral` after it for the Mistral key.
- Any change to the system prompt (`SpecInstructions`) can move totals to the wrong level without a warning. Run `dotnet run poc/prompt-check.cs -- 8` and the benchmark afterwards. Both cost credit and need the `xaf-postgres` container.
- After a change in `ReportSpecTranslator`, run `dotnet run poc/translator-check.cs` and `dotnet run poc/nesting-check.cs`.
- After a change in `ViewQuery`, `ChartBuilder` or `CrossTabBuilder`, run `dotnet run poc/chart-check.cs` and `dotnet run poc/crosstab-check.cs`. They need the container, no credit.
- "0 validation issues" does not prove that a report is right.
- The designer shows sample data in a chart and field names in a cross tab. The preview shows the real data.
- In a cross tab with two row fields, the subtotal of rows without a date prints only "Total". The row itself says "(none)".
- The designer's error list shows one message (XRE021) on a product name in a table, also without charts. It is harmless.
- Reports with five or more fields per order that were made before RPT-026 still count as edited by hand, so Modify saves its result beside them.
- The test data has invoices with orders of several customers. The benchmark does not check which customer an invoice shows.
- The development database was re-seeded on 2026-12-19: the accents are right now, and it holds no saved reports. Seed it the way the README says; piping the file through PowerShell probably broke the accents before.
