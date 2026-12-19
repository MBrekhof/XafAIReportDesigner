# Session handoff, 2026-12-19

## State

RPT-025 and RPT-026 are merged to `master`, reviewed by Mistral Vibe (`DOCS/reviews/2026-12-19-rpt-025/` and `-026/`).

- **Default model:** claude-opus-5-5 in both hosts, setting `AI:GenerateModel`, because the app will run on Anthropic keys (Martin, for WLNCentral). Keys: `Anthropic:ApiKey` and `OpenAI:ApiKey`. The dropdown shows the models of every provider that has a key. All of it is in `AIModels` (Module).
- **"Fix Issues with AI":** runs on claude-opus-5-5, or on gpt-5.4-mini without an Anthropic key.
- **Keys:** `poc/set-anthropic-key.ps1` writes the Anthropic key to the `appsettings.Development.json` of both hosts.
- **Benchmark with newer models:** we keep our own pipeline. Numbers: `DOCS/RPT-020-benchmark.md`.

## Next

Martin confirms RPT-026 on the board; then add its entry to `DOCS/DONE.md`. Nothing was changed in WLNCentral; that goes through its own board.

## Not tested

- In the WinForms app only the start was tested. Generate, Modify, the message box with omitted parts and "Fix Issues with AI" were not clicked there. All but the message box were tested in the web app with Claude.
- "Fix Issues with AI" on Claude gave a suggestion, not a change to apply. gpt-5.4-mini did the same on that error.

## Watch out

- Any change to the system prompt (`SpecInstructions`) can move totals to the wrong level without a warning. Run `dotnet run poc/prompt-check.cs -- 8` and the benchmark afterwards. Both cost credit and need the `xaf-postgres` container.
- "0 validation issues" does not prove that a report is right.
- Reports with five or more fields per order that were made before RPT-026 still count as edited by hand, so Modify saves its result beside them.
- The test data has invoices with orders of several customers. The benchmark does not check which customer an invoice shows.
- Text such as "snabbköp" in the development database is stored with broken accents. `seed-postgres.sql` itself is fine, so the import went wrong, probably by piping the file through PowerShell.
