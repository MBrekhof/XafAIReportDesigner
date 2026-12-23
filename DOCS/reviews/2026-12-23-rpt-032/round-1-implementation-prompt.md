REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

Branch `review-hardening-and-google` against `master`: two commits that nobody reviewed, plus the uncommitted change on top. Diff: `DOCS/reviews/2026-12-23-rpt-032/change.diff`. Key files, all under `XafAIReportDesigner/`: in `XafAIReportDesigner.Module/Services/` `SchemaSqlDataSourceFactory.cs`, `ReportDataV2Store.cs`, `SpecPipeline.cs`, `AIModels.cs`, `ViewQuery.cs`; in `XafAIReportDesigner.Web/` `Services/AIReportService.cs`, `Services/ReportDataV2Storage.cs`, `Components/Shared/AiRunPanel.razor`, `Components/Pages/Home.razor`, `Program.cs`; `XafAIReportDesigner.ReportDesigner/AIReportDesignerForm.cs`. Also `.github/workflows/ci.yml`, `poc/set-api-key.ps1`, `README.md`, `CLAUDE.md`, `DOCS/RPT-020-benchmark.md`.

Checks that pass: the solution build without warnings; `poc/translator-check.cs`, `store-check.cs`, `nesting-check.cs`, `chart-check.cs`, `crosstab-check.cs`; the benchmark (20 of 20) and `poc/prompt-check.cs -- 8` on claude-opus-5-5 and gemini-helium; Generate and Modify in the web app with only a Google key.

## The design

1. Google is a fourth provider in `AIModels`, with gemini-helium. "Fix Issues with AI" (a DevExpress feature that calls tools) does not work on Gemini through LLMTornado, so `FixIssuesModel` skips it, and both hosts leave the feature off when it is null.
2. Two foreign keys from one table to the same other table get relation names of their own. Names of single foreign keys stay the same, because saved reports use them.
3. The store ignores soft-deleted rows (`GCRecord`), and the home page reads the AI badge with one query instead of loading every layout.
4. Leaving the web page during a run cancels it; the result is not saved.
5. Shared helpers (connection, schema text, data type name) moved from both hosts into `SchemaSqlDataSourceFactory`.

## Earlier rounds

None for this card.

## Accepted, do not report

- API keys are plain text in a git-ignored settings file (the owner's rule).
- The CI workflow does nothing until the secret with the DevExpress feed is set.
- With a Gemini default and an Anthropic or OpenAI key, "Fix Issues with AI" runs on that other provider (the README says so).

## Scope

Correctness only. Not wanted: style, naming, praise, redesigns, features for later cards, contrived cases. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Can the store changes lose or overwrite a report, for example a name that a soft-deleted row still holds? Compare with the unique index in the seed file and in the store.
2. Can the new relation names break a report that was saved before, or make the names in the data source, the prompt, the validation and `ViewQuery` differ from each other? Who still uses `KeyColumn`?
3. Cancellation: can a report still be saved after the user left, can a good result be lost while the user is still there, or is anything disposed twice in a harmful way?
4. Does anything break in either host when `FixIssuesModel` is null?
5. Can the CI workflow leak the feed secret, for example in a log or for a pull request from a fork?
6. Can `poc/set-api-key.ps1` damage a settings file or show a key?
7. Does any statement in the documents contradict the code, another document or itself?
8. Every ASSUMPTION the change depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss, a leaked key, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
