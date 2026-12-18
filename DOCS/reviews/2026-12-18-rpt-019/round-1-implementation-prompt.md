REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The uncommitted change for card RPT-019 in this repo, as a diff: `DOCS/reviews/2026-12-18-rpt-019/change.diff`. Key files:
- the three csproj files under `XafAIReportDesigner/`
- `poc/*.cs` (package lines only)
- `README.md`, `CLAUDE.md` (version lines only)

## The design

A version upgrade with no source changes: DevExpress 26.1.3 to 26.2.3, EF Core 8.0.18 to 10.0.16, Npgsql.EntityFrameworkCore.PostgreSQL 8.* to 10.* (resolves to 10.0.4), Microsoft.Extensions.Configuration.Json 9.* to 10.* (DevExpress.DataAccess 26.2.3 needs at least 10.0.16). The floating versions were already floating; that is this repo's convention.

Measured by Claude on 26.2.3:
- The solution builds with 0 errors. The SQLitePCLRaw advisory (GHSA-2m69-gcr7-jv3q) is gone: the package resolves to 2.1.14.
- `poc/translator-check.cs`, `poc/nesting-check.cs` and `poc/store-check.cs` pass. `poc/generate-poc.cs` and `poc/dump-layout.cs` compile; they were not run.
- Web host, driven with Playwright, next to the same flow on 26.1.3: open, edit, save, reopen, preview (20 pages). Same result on both.
- WinForms host, the real form driven in process: load from the database, edit, save, reload, preview (20 pages), in the default skin and a dark skin.
- Ten layouts saved by 26.1.3 with a fingerprint (`ReportSpecTranslator.HasManualEdits`) load in 26.2.3 without reading as edited.

## Earlier rounds

None. There is no assumption register in this repo.

## Accepted, do not report

- OpenTelemetry.Api 1.14.0 (moderate advisory) comes in through LlmTornado.Microsoft.Extensions.AI, not through this change.
- The CA1416 warnings about System.Drawing in `ReportSpecTranslator.cs` existed before.
- The design analyzer shows "The data member is invalid" on these reports in 26.1.3 as well.
- Generation through the LLM was not run; card RPT-020 does that.
- `DOCS/RPT-010-concept.md` and `DOCS/DONE.md` name old versions; they are history.

## Scope

Correctness of this change only. Not wanted: style, naming, praise, features deferred to later cards. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Earlier findings: none, skip.
2. Is there code in this repo (entities, `ReportDataV2Store`, `SchemaSqlDataSourceFactory`, the two hosts, `poc/`) whose behaviour changes at runtime with EF Core 10, Npgsql 10 or DevExpress 26.2.3 and that the measurements above do not cover? Name the code and the documented breaking change.
3. Does any package version in the repo still conflict with, or silently lag behind, the new set (project files, `#:package` lines)?
4. Does any text outside the accepted list still state an old version as current?
5. Every ASSUMPTION the design depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
