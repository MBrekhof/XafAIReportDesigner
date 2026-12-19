REVIEW ONLY. No file changes, no state-changing git, no processes, no builds. Never open `appsettings.Development.json` or `appsettings.Local.json`.

## What is reviewed

The last three commits on branch `board-fixes`: `bf0af1b` (RPT-022, round 1 fixes), `5e2e757` (RPT-021), `94311a6` (RPT-020 result and docs). Diff: `DOCS/reviews/2026-12-19-rpt-021/change.diff`. Key files: `SpecPipeline.cs`, `ReportSpecTranslator.cs` (`LayoutFingerprint`, `OwnerLevel`, prompt text), the web host's `Program.cs` and `AIReportService.cs`, `AIReportDesignerForm.cs`, `DOCS/RPT-020-benchmark.md`.

Checks that pass: the solution build, `poc/translator-check.cs`, `poc/nesting-check.cs`. In the web app with gpt-5.4-mini: generate, Save As without edits (no manual edit reported), a copy with a misspelled field, "Fix Issues with AI", Apply, Save As (the field is right, the report counts as edited, the preview works). The WinForms app starts with the behavior attached; the fixer was not clicked there. Benchmark runs are in the document. Your sandbox cannot build; do not try.

## The design

1. `LayoutFingerprint` (stored with the spec, compared before Modify) covers parameter settings, pick list settings and query filters. It skips the two margin bands themselves, because the web designer adds empty ones on save; controls inside them still count. Reports saved earlier must keep their fingerprint.
2. `OwnerLevel`: `per` of a total may name a relation or the view it leads to. With one level, a total per that level belongs to the master row. A total per the innermost of several levels is still refused.
3. `RollBestAsync` tells the next roll what was wrong with the last one (invalid JSON, validation issues, or the translator's refusal). The best roll still wins.
4. After the rolls, `RebuildResultSchema` puts the result schema in the layout. A failure is only reported in the status text.
5. DevExpress's report design troubleshooter is registered in both hosts with the default model. The user approves each change. It sends error texts, object paths, field names and expressions, no rows (read from the logs).

## Earlier rounds

`DOCS/reviews/2026-12-18-rpt-022/round-1-implementation-decisions.md`.

## Accepted, do not report

- The troubleshooter uses the default model, not the one picked in the top bar.
- Reports saved earlier hold no result schema until they are generated or modified again.
- A total at the wrong level in a valid spec is not detected (documented in the README).
- Microsoft.Extensions.AI and LLMTornado versions float (`*`).

## Scope

Correctness of these commits only. Not wanted: style, naming, praise, redesigns, features for later cards. This is a single-user tool. An empty findings list is the right answer when the change is sound; do not pad.

## Questions

1. Is the RPT-022 finding really fixed? Which change in a parameter or query filter still escapes the fingerprint?
2. Can a report with a fingerprint from before this change now read as edited, without an edit?
3. Can `OwnerLevel` now give a total to the wrong rows for a spec that names the rows correctly, for example a self-relation or two levels of the same view?
4. Can the feedback text make a later roll worse in a way that loses a good one, or carry something over that belongs to another request?
5. Does `RebuildResultSchema` put credentials in the saved layout, change the fingerprint, or break a report with a parameter?
6. Are both registrations right for their lifetime and disposal, also when two web users fix a report at the same time? Check DevExpress claims against the installed source in `C:\Program Files\DevExpress 26.2\Components\Sources` or the docs.
7. Does any statement in `DOCS/RPT-020-benchmark.md`, README or CLAUDE.md contradict the code or itself?
8. Every ASSUMPTION the design depends on: name the check that proves it, or say none exists.

## Finding format

For each finding: a severity (BLOCKING = data loss in the output, or a wrong claim the design rests on; SHOULD-FIX; ACCEPTED-RISK), the file and line, the concrete input that goes wrong, a fix, and VERIFIED or ASSUMPTION.

Write findings as soon as you have them; be economical with tool calls.

The last line exactly:
BLOCKING: n, SHOULD-FIX: n, ACCEPTED-RISK: n
