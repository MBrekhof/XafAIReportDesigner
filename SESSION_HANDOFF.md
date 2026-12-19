# Session handoff, 2026-12-19

## State

RPT-025 is on branch `rpt-025-gpt6-benchmark`, reviewed by Mistral Vibe (`DOCS/reviews/2026-12-19-rpt-025/`). It is not merged: that waits for Martin.

- **Default model:** Generate and Modify now use gpt-6-luna in both hosts. "Fix Issues with AI" is fixed to gpt-5.4-mini in the code, because gpt-6 models refuse its tool calls.
- **Settings:** the unused `OpenAI:Model` is now `OpenAI:GenerateModel`, also in both local `appsettings.Development.json` files.
- **Benchmark with newer models:** we keep our own pipeline. DevExpress got invoices right only with Claude Opus 5.5, with a workaround, at about $1.80 per report. Numbers: `DOCS/RPT-020-benchmark.md`.
- **Claude in the benchmark:** `poc/dx-benchmark.cs` runs `claude-*` models. The key is in `Anthropic:ApiKey` of the ReportDesigner's `appsettings.Development.json`; `poc/set-anthropic-key.ps1` sets it. The apps themselves still only use OpenAI.

## Next

Martin confirms RPT-025; then merge the branch and add the entry to `DOCS/DONE.md`.

## Not tested

- In the WinForms app only the start was tested. Generate, Modify, the message box with omitted parts and "Fix Issues with AI" were not clicked there. All but the message box were tested in the web app with the new default.
- `poc/prompt-check.cs` was not run with Claude.

## Watch out

- Any change to the system prompt (`SpecInstructions`) can move totals to the wrong level without a warning. Run `dotnet run poc/prompt-check.cs -- 8` and the benchmark afterwards. Both cost credit and need the `xaf-postgres` container.
- "0 validation issues" does not prove that a report is right.
- The test data has invoices with orders of several customers. The benchmark does not check which customer an invoice shows.
- Text such as "snabbköp" in the development database is stored with broken accents. `seed-postgres.sql` itself is fine, so the import went wrong, probably by piping the file through PowerShell.
